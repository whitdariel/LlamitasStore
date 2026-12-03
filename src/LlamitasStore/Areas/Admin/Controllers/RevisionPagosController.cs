using System.ComponentModel.DataAnnotations;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services.Pagos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LlamitasStore.Areas.Admin.Controllers;

/// <summary>Verificación de pagos manuales (QR, transferencia, contra entrega) y reembolsos pendientes.</summary>
[Area("Admin")]
[Route("admin/pagos")]
[Authorize(Roles = Roles.Personal)]
public class RevisionPagosController : Controller
{
    private readonly ServicioPagos _pagos;
    private readonly UserManager<Usuario> _usuarios;
    private readonly ILogger<RevisionPagosController> _logger;

    public RevisionPagosController(ServicioPagos pagos, UserManager<Usuario> usuarios, ILogger<RevisionPagosController> logger)
    {
        _pagos = pagos;
        _usuarios = usuarios;
        _logger = logger;
    }

    private int UsuarioId => int.Parse(_usuarios.GetUserId(User)!);

    public record RevisionVm(IReadOnlyList<PagoPorRevisar> PorRevisar, IReadOnlyList<PagoPorRevisar> PorReembolsar);

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(new RevisionVm(await _pagos.ListarPorRevisarAsync(incluirContraEntrega: true, ct), await _pagos.ListarPorReembolsarAsync(ct)));

    /// <summary>Muestra el comprobante descifrado. No se guarda en caché del navegador ni de proxies.</summary>
    [HttpGet("{id:int}/comprobante")]
    public async Task<IActionResult> Comprobante(int id, CancellationToken ct)
    {
        var c = await _pagos.ObtenerComprobanteAsync(id, ct);
        if (c is null) return NotFound();
        _logger.LogInformation("Comprobante del pago {Pago} visto por {Usuario}", id, UsuarioId);
        Response.Headers.CacheControl = "no-store, private";
        var extension = c.Value.Tipo switch { "application/pdf" => "pdf", "image/png" => "png", "image/webp" => "webp", _ => "jpg" };
        Response.Headers.ContentDisposition = $"inline; filename=\"comprobante-{c.Value.Numero}.{extension}\"";
        return File(c.Value.Contenido, c.Value.Tipo);
    }

    [HttpPost("{id:int}/confirmar")]
    public async Task<IActionResult> Confirmar(int id, CancellationToken ct)
    {
        var error = await _pagos.ConfirmarManualAsync(id, UsuarioId, ct);
        TempData[error is null ? "Exito" : "Error"] = error ?? "Pago confirmado. El pedido pasó a Confirmado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/rechazar")]
    public async Task<IActionResult> Rechazar(int id, [StringLength(300)] string? motivo, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(motivo) || !ModelState.IsValid)
        {
            TempData["Error"] = "Escribe el motivo del rechazo (máx. 300 caracteres): el cliente lo verá.";
            return RedirectToAction(nameof(Index));
        }
        var error = await _pagos.RechazarManualAsync(id, UsuarioId, motivo, ct);
        TempData[error is null ? "Exito" : "Error"] = error ?? "Pago rechazado. Avisamos al cliente para que suba otro comprobante.";
        return RedirectToAction(nameof(Index));
    }
}
