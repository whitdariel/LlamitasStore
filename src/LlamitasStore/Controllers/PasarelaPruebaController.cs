using System.Security.Cryptography;
using System.Text.Json;
using LlamitasStore.Data;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services.Pagos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LlamitasStore.Controllers;

/// <summary>
/// Página de pago SIMULADA (hace de "sitio de la pasarela" en modo prueba). No mueve dinero.
/// Solo funciona en Development o con Pagos:Prueba:PermitirEnProduccion = true.
/// Igual que una pasarela real, no le entrega la tarjeta a la tienda: solo envía un webhook firmado con
/// el resultado, la marca y los últimos 4 dígitos.
/// </summary>
[Authorize]
[Route("pasarela-prueba")]
public class PasarelaPruebaController : Controller
{
    public const string TarjetaAprobada = "4242424242424242";
    public const string TarjetaRechazada = "4000000000000002";
    public const string TarjetaSinFondos = "4000000000009995";

    private readonly AppDbContext _db;
    private readonly ServicioPagos _pagos;
    private readonly IEnumerable<IPasarelaPago> _pasarelas;
    private readonly UserManager<Usuario> _usuarios;
    private readonly IWebHostEnvironment _entorno;
    private readonly IConfiguration _config;

    public PasarelaPruebaController(AppDbContext db, ServicioPagos pagos, IEnumerable<IPasarelaPago> pasarelas,
        UserManager<Usuario> usuarios, IWebHostEnvironment entorno, IConfiguration config)
    {
        _db = db;
        _pagos = pagos;
        _pasarelas = pasarelas;
        _usuarios = usuarios;
        _entorno = entorno;
        _config = config;
    }

    private bool Habilitada => _entorno.IsDevelopment() || _config.GetValue("Pagos:Prueba:PermitirEnProduccion", false);

    public record SesionPrueba(string Id, string Numero, MetodoPago Metodo, decimal Monto, string Moneda, DateTime? Expira, string? Error);

    [HttpGet("{id}")]
    public async Task<IActionResult> Index(string id, CancellationToken ct)
    {
        var s = await CargarAsync(id, ct);
        return s is null ? NotFound() : View(s);
    }

    [HttpPost("{id}")]
    public async Task<IActionResult> Procesar(string id, string accion, string? tarjeta, string? vencimiento, string? cvv, CancellationToken ct)
    {
        var s = await CargarAsync(id, ct);
        if (s is null) return NotFound();
        var pasarela = _pasarelas.OfType<PasarelaPrueba>().First(p => p.Metodo == s.Metodo);

        string tipo;
        string? motivo = null;
        var detalles = new Dictionary<string, string> { ["modo"] = "prueba" };

        if (accion == "cancelar")
            return Redirect($"/checkout/confirmado/{s.Numero}");

        if (s.Metodo == MetodoPago.Tarjeta)
        {
            var numero = new string((tarjeta ?? "").Where(char.IsDigit).ToArray());
            if (!LuhnValido(numero) || !VencimientoValido(vencimiento) || cvv is null || cvv.Length is < 3 or > 4 || !cvv.All(char.IsDigit))
                return View("Index", s with { Error = "Revisa los datos de la tarjeta de prueba." });

            // Solo se conserva lo que guardaría una pasarela real para mostrar: marca y últimos 4 dígitos.
            detalles["marca"] = Marca(numero);
            detalles["ultimos4"] = numero[^4..];
            (tipo, motivo) = numero switch
            {
                TarjetaRechazada => ("pago.rechazado", "El banco emisor rechazó la tarjeta."),
                TarjetaSinFondos => ("pago.rechazado", "Fondos insuficientes."),
                _ => ("pago.aprobado", null)
            };
            numero = string.Empty; // no se guarda ni se registra en ningún log
        }
        else
        {
            tipo = accion == "expirar" ? "pago.expirado" : "pago.aprobado";
            if (tipo == "pago.aprobado") detalles["transaccion"] = "SIM-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
            if (tipo == "pago.expirado") motivo = "La orden de pago cripto expiró sin recibir fondos.";
        }

        // Se arma y firma el webhook exactamente como lo enviaría la pasarela, y pasa por la misma verificación.
        var evento = new PasarelaPrueba.EventoPrueba("evt_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(10)),
            tipo, s.Id, s.Monto, s.Moneda, detalles, motivo);
        var cuerpo = JsonSerializer.Serialize(evento, PasarelaPrueba.Json);
        var cabeceras = new HeaderDictionary { [PasarelaPrueba.CabeceraFirma] = pasarela.Firmar(cuerpo) };
        await _pagos.ProcesarWebhookAsync(pasarela.Proveedor, cabeceras, cuerpo, ct);

        return Redirect($"/checkout/confirmado/{s.Numero}");
    }

    private async Task<SesionPrueba?> CargarAsync(string id, CancellationToken ct)
    {
        if (!Habilitada) return null;
        var usuarioId = int.Parse(_usuarios.GetUserId(User)!);
        var p = await _db.Pagos.AsNoTracking()
            .Where(x => x.IdExterno == id && x.Proveedor!.StartsWith("prueba-") && x.Pedido.UsuarioId == usuarioId && x.Estado == EstadoPago.Pendiente)
            .Select(x => new { x.IdExterno, x.Pedido.Numero, x.Metodo, x.MontoExterno, x.MonedaExterna, x.FechaExpiracion })
            .FirstOrDefaultAsync(ct);
        return p is null ? null : new SesionPrueba(p.IdExterno!, p.Numero, p.Metodo, p.MontoExterno ?? 0, p.MonedaExterna ?? "BOB", p.FechaExpiracion, null);
    }

    private static bool LuhnValido(string n)
    {
        if (n.Length is < 13 or > 19) return false;
        var suma = 0;
        for (var i = 0; i < n.Length; i++)
        {
            var d = n[n.Length - 1 - i] - '0';
            if (i % 2 == 1) { d *= 2; if (d > 9) d -= 9; }
            suma += d;
        }
        return suma % 10 == 0;
    }

    private static bool VencimientoValido(string? v)
    {
        var partes = (v ?? "").Split('/');
        return partes.Length == 2 && int.TryParse(partes[0], out var mes) && int.TryParse(partes[1], out var anio)
               && mes is >= 1 and <= 12 && new DateOnly(2000 + anio % 100, mes, 1).AddMonths(1) > DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private static string Marca(string n) => n[0] switch
    {
        '4' => "Visa",
        '5' or '2' => "Mastercard",
        '3' when n.Length > 1 && n[1] is '4' or '7' => "American Express",
        _ => "Tarjeta"
    };
}
