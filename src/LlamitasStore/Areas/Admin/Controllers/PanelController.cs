using System.Globalization;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services;
using LlamitasStore.Services.Pagos;
using LlamitasStore.Services.Reportes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LlamitasStore.Areas.Admin.Controllers;

/// <summary>Resumen de ventas del día, la semana y el mes (cierre de caja). Solo administradores.</summary>
[Area("Admin")]
[Route("admin")]
[Authorize(Roles = Roles.Personal)]
public class PanelController : Controller
{
    private readonly ServicioReportes _reportes;
    private readonly ServicioPagos _pagos;
    private readonly AjustesTienda _tienda;

    public PanelController(ServicioReportes reportes, ServicioPagos pagos, AjustesTienda tienda)
    {
        _reportes = reportes;
        _pagos = pagos;
        _tienda = tienda;
    }

    [HttpGet("")]
    public IActionResult Index() =>
        User.IsInRole(Roles.Administrador) ? RedirectToAction(nameof(Resumen)) : RedirectToAction("Index", "RevisionPagos");

    [HttpGet("resumen")]
    [Authorize(Roles = Roles.Administrador)]
    public async Task<IActionResult> Resumen(string? periodo, string? fecha, CancellationToken ct)
    {
        var (p, f) = Leer(periodo, fecha);
        var reporte = await _reportes.GenerarAsync(p, f, ct);
        ViewData["PorRevisar"] = (await _pagos.ListarPorRevisarAsync(incluirContraEntrega: false, ct)).Count(x => x.Estado == EstadoPago.EnRevision);
        ViewData["PorReembolsar"] = (await _pagos.ListarPorReembolsarAsync(ct)).Count;
        ViewData["Hoy"] = _reportes.HoyLocal;
        return View(reporte);
    }

    [HttpGet("resumen/exportar")]
    [Authorize(Roles = Roles.Administrador)]
    public async Task<IActionResult> Exportar(string? periodo, string? fecha, CancellationToken ct)
    {
        var (p, f) = Leer(periodo, fecha);
        var reporte = await _reportes.GenerarAsync(p, f, ct);
        var nombre = $"reporte-{p.ToString().ToLowerInvariant()}-{reporte.Rango.Inicio:yyyy-MM-dd}.csv";
        Response.Headers.CacheControl = "no-store";
        return File(ServicioReportes.ACsv(reporte, _tienda.Moneda), "text/csv; charset=utf-8", nombre);
    }

    private (Periodo, DateOnly) Leer(string? periodo, string? fecha)
    {
        var p = periodo?.ToLowerInvariant() switch { "semana" => Periodo.Semana, "mes" => Periodo.Mes, _ => Periodo.Dia };
        var f = DateOnly.TryParseExact(fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                && d.Year is > 2000 and < 2100 ? d : _reportes.HoyLocal;
        return (p, f);
    }
}
