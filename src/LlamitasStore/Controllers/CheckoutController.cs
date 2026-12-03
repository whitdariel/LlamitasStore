using LlamitasStore.Infraestructura;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services;
using LlamitasStore.Services.Correo;
using LlamitasStore.Services.Cuentas;
using LlamitasStore.Services.Pagos;
using LlamitasStore.Services.Ventas;
using LlamitasStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LlamitasStore.Controllers;

/// <summary>Finalizar compra: dirección, método de pago, pago y confirmación. Requiere sesión.</summary>
[Authorize]
[Route("checkout")]
public class CheckoutController : Controller
{
    private readonly ServicioCarrito _carrito;
    private readonly ServicioPedidos _pedidos;
    private readonly ServicioPagos _pagos;
    private readonly ServicioDirecciones _direcciones;
    private readonly UserManager<Usuario> _usuarios;
    private readonly AjustesTienda _tienda;
    private readonly IEnviadorCorreo _correo;
    private readonly PlantillasCorreo _plantillas;
    private readonly ILogger<CheckoutController> _logger;

    public CheckoutController(ServicioCarrito carrito, ServicioPedidos pedidos, ServicioPagos pagos, ServicioDirecciones direcciones,
        UserManager<Usuario> usuarios, AjustesTienda tienda, IEnviadorCorreo correo, PlantillasCorreo plantillas, ILogger<CheckoutController> logger)
    {
        _carrito = carrito;
        _pedidos = pedidos;
        _pagos = pagos;
        _direcciones = direcciones;
        _usuarios = usuarios;
        _tienda = tienda;
        _correo = correo;
        _plantillas = plantillas;
        _logger = logger;
    }

    private int UsuarioId => int.Parse(_usuarios.GetUserId(User)!);
    private DuenoCarrito Dueno => new(UsuarioId, null);

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var carrito = await _carrito.ObtenerAsync(Dueno, ct);
        if (carrito.EstaVacio) return RedirectToAction("Index", "Carrito");

        var direcciones = await _direcciones.ListarAsync(UsuarioId, ct);
        var vm = new CheckoutVm { DireccionId = direcciones.FirstOrDefault(d => d.EsPredeterminada)?.Id, MetodoPago = MetodoPago.ContraEntrega };
        return View(await PaginaAsync(carrito, direcciones, vm, ct));
    }

    [HttpPost("confirmar")]
    [EnableRateLimiting(PoliticasLimite.Formularios)]
    public async Task<IActionResult> Confirmar(CheckoutVm vm, CancellationToken ct)
    {
        var carrito = await _carrito.ObtenerAsync(Dueno, ct);
        // Doble clic o pestaña vieja: si el carrito ya se convirtió en pedido, no se crea otro.
        if (carrito.EstaVacio) return RedirectToAction("Pedidos", "MiCuenta");

        if (!carrito.PuedeComprar)
        {
            TempData["Error"] = "Algunos productos de tu carrito cambiaron de disponibilidad. Revísalo antes de continuar.";
            return RedirectToAction("Index", "Carrito");
        }

        if (!ModelState.IsValid)
            return View("Index", await PaginaAsync(carrito, await _direcciones.ListarAsync(UsuarioId, ct), vm, ct));

        var r = await _pedidos.CrearDesdeCarritoAsync(UsuarioId, vm, await _pagos.MetodosDisponiblesAsync(ct), ct);
        if (!r.Exito)
        {
            foreach (var e in r.Errores) ModelState.AddModelError(string.Empty, e);
            var actualizado = await _carrito.ObtenerAsync(Dueno, ct);
            return View("Index", await PaginaAsync(actualizado, await _direcciones.ListarAsync(UsuarioId, ct), vm, ct));
        }

        await EnviarConfirmacionAsync(r.Numero!, ct);
        return vm.MetodoPago is MetodoPago.Tarjeta or MetodoPago.Cripto
            ? await IrAPagarAsync(r.Numero!, ct)
            : RedirectToAction(nameof(Confirmado), new { numero = r.Numero });
    }

    /// <summary>Reintentar el pago en línea (tarjeta rechazada, se cerró la pestaña de la pasarela, etc.).</summary>
    [HttpPost("pagar/{numero}")]
    [EnableRateLimiting(PoliticasLimite.Formularios)]
    public Task<IActionResult> Pagar(string numero, CancellationToken ct) => IrAPagarAsync(numero, ct);

    private async Task<IActionResult> IrAPagarAsync(string numero, CancellationToken ct)
    {
        var r = await _pagos.IniciarPagoEnLineaAsync(UsuarioId, numero, _pagos.UrlBase(Request), ct);
        if (!r.Exito)
        {
            TempData["Error"] = r.Error;
            return RedirectToAction(nameof(Confirmado), new { numero });
        }
        // Pasarela simulada: ruta local. Pasarela real: página intermedia que lleva al sitio seguro del proveedor.
        return r.UrlPago!.StartsWith('/') ? LocalRedirect(r.UrlPago) : View("IrAPagar", r.UrlPago);
    }

    [HttpGet("confirmado/{numero}")]
    public async Task<IActionResult> Confirmado(string numero, CancellationToken ct)
    {
        var pedido = await _pedidos.ObtenerAsync(UsuarioId, numero, ct);
        if (pedido is null) return NotFound();
        return View(await _pagos.ArmarEstadoAsync(pedido, ct));
    }

    /// <summary>Comprobante de pago QR o transferencia. Se guarda cifrado; solo el personal de la tienda lo puede abrir.</summary>
    [HttpPost("comprobante/{numero}")]
    [EnableRateLimiting(PoliticasLimite.Formularios)]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> SubirComprobante(string numero, IFormFile? archivo, string? referencia, string? volver, CancellationToken ct)
    {
        if (referencia is { Length: > 100 }) referencia = referencia[..100];
        var error = await _pagos.SubirComprobanteAsync(UsuarioId, numero, archivo!, referencia, ct);
        TempData[error is null ? "Exito" : "Error"] = error ?? "Recibimos tu comprobante. Te avisaremos cuando confirmemos el pago.";
        return volver == "cuenta"
            ? RedirectToAction("Pedido", "MiCuenta", new { numero })
            : RedirectToAction(nameof(Confirmado), new { numero });
    }

    private async Task<CheckoutPaginaVm> PaginaAsync(CarritoVista carrito, IReadOnlyList<Direccion> direcciones, CheckoutVm vm, CancellationToken ct)
    {
        var disponibles = await _pagos.MetodosDisponiblesAsync(ct);
        var enPrueba = disponibles.Where(_pagos.EsPrueba).ToHashSet();
        return new(carrito, direcciones, vm, _tienda.Obtener(ClavesAjuste.DatosTransferencia), disponibles, enPrueba,
            _pagos.Opciones.MinutosExpiracionEnLinea);
    }

    private async Task EnviarConfirmacionAsync(string numero, CancellationToken ct)
    {
        try
        {
            var usuario = await _usuarios.GetUserAsync(User);
            var pedido = await _pedidos.ObtenerAsync(UsuarioId, numero, ct);
            if (usuario?.Email is null || pedido is null) return;
            var (asunto, html) = _plantillas.PedidoRecibido(usuario.Nombre, numero, _tienda.Dinero(pedido.Total),
                TextosPedido.Metodo(pedido.MetodoPago), Url.Action("Pedido", "MiCuenta", new { numero }, Request.Scheme)!,
                pedido.MetodoPago == MetodoPago.Transferencia ? _tienda.Obtener(ClavesAjuste.DatosTransferencia) : null);
            await _correo.EnviarAsync(usuario.Email, asunto, html, ct);
        }
        catch (Exception ex)
        {
            // El pedido ya está registrado: un fallo del correo no debe deshacerlo.
            _logger.LogWarning(ex, "No se pudo enviar la confirmación del pedido {Numero}", numero);
        }
    }
}
