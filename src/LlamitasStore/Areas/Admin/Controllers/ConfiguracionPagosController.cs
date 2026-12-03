using System.ComponentModel.DataAnnotations;
using System.Globalization;
using LlamitasStore.Data;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services;
using LlamitasStore.Services.Pagos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LlamitasStore.Areas.Admin.Controllers;

/// <summary>QR de cobro, instrucciones de pago y tasa de cripto. Las claves de las pasarelas NO se editan aquí (van en user-secrets).</summary>
[Area("Admin")]
[Route("admin/configuracion-pagos")]
[Authorize(Roles = Roles.Administrador)]
public class ConfiguracionPagosController : Controller
{
    private readonly AppDbContext _db;
    private readonly ServicioPagos _pagos;
    private readonly AjustesTienda _ajustes;
    private readonly SelectorPasarelas _pasarelas;

    public ConfiguracionPagosController(AppDbContext db, ServicioPagos pagos, AjustesTienda ajustes, SelectorPasarelas pasarelas)
    {
        _db = db;
        _pagos = pagos;
        _ajustes = ajustes;
        _pasarelas = pasarelas;
    }

    public class ConfiguracionPagosVm
    {
        [StringLength(1000)] public string? InstruccionesQr { get; set; }
        [StringLength(1000)] public string? InstruccionesTransferencia { get; set; }
        [StringLength(20)] public string? BsPorUsdt { get; set; }
        public IFormFile? ImagenQr { get; set; }

        public bool TieneQr { get; set; }
        public string? PasarelaTarjeta { get; set; }
        public string? PasarelaCripto { get; set; }
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await ArmarAsync(new ConfiguracionPagosVm
    {
        InstruccionesQr = _ajustes.Obtener(ClavesAjuste.InstruccionesQr),
        InstruccionesTransferencia = _ajustes.Obtener(ClavesAjuste.DatosTransferencia),
        BsPorUsdt = _ajustes.ObtenerDecimal(ClavesAjuste.BsPorUsdt) is var t and > 0 ? t.ToString("0.####", CultureInfo.InvariantCulture) : null
    }, ct));

    [HttpPost("")]
    [RequestSizeLimit(4 * 1024 * 1024)]
    public async Task<IActionResult> Index(ConfiguracionPagosVm vm, CancellationToken ct)
    {
        decimal? tasa = null;
        if (!string.IsNullOrWhiteSpace(vm.BsPorUsdt))
        {
            // Acepta "6,96" o "6.96" sin depender del idioma del servidor.
            if (decimal.TryParse(vm.BsPorUsdt.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var t) && t is > 0 and < 1000)
                tasa = t;
            else
                ModelState.AddModelError(nameof(vm.BsPorUsdt), "Escribe una tasa válida (ej.: 6,96).");
        }
        if (!ModelState.IsValid) return View(await ArmarAsync(vm, ct));

        if (vm.ImagenQr is { Length: > 0 })
        {
            var error = await _pagos.GuardarQrAsync(vm.ImagenQr, ct);
            if (error is not null)
            {
                ModelState.AddModelError(nameof(vm.ImagenQr), error);
                return View(await ArmarAsync(vm, ct));
            }
        }

        await GuardarAjusteAsync(ClavesAjuste.InstruccionesQr, vm.InstruccionesQr?.Trim() ?? "", "Instrucciones que ve el cliente al pagar con QR", ct);
        await GuardarAjusteAsync(ClavesAjuste.DatosTransferencia, vm.InstruccionesTransferencia?.Trim() ?? "", "Instrucciones que ve el cliente al pagar por transferencia", ct);
        await GuardarAjusteAsync(ClavesAjuste.BsPorUsdt, tasa?.ToString(CultureInfo.InvariantCulture) ?? "", "Bs. por 1 USDT (cobros en cripto)", ct);
        await _db.SaveChangesAsync(ct);
        _ajustes.Invalidar();

        TempData["Exito"] = "Configuración de pagos guardada.";
        return RedirectToAction(nameof(Index));
    }

    private async Task GuardarAjusteAsync(string clave, string valor, string descripcion, CancellationToken ct)
    {
        var a = await _db.Ajustes.FirstOrDefaultAsync(x => x.Clave == clave, ct);
        if (a is null) _db.Ajustes.Add(new AjusteTienda { Clave = clave, Valor = valor, Descripcion = descripcion });
        else a.Valor = valor;
    }

    private async Task<ConfiguracionPagosVm> ArmarAsync(ConfiguracionPagosVm vm, CancellationToken ct)
    {
        vm.TieneQr = await _pagos.ObtenerQrAsync(ct) is not null;
        vm.PasarelaTarjeta = Describir(_pasarelas.Para(MetodoPago.Tarjeta));
        vm.PasarelaCripto = Describir(_pasarelas.Para(MetodoPago.Cripto));
        return vm;

        static string? Describir(IPasarelaPago? p) => p is null ? null : p.EsPrueba ? $"{p.Proveedor} (modo prueba, no cobra dinero real)" : p.Proveedor;
    }
}
