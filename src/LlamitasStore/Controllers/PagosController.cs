using System.Text;
using LlamitasStore.Services.Pagos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LlamitasStore.Controllers;

/// <summary>Endpoints públicos de pagos: webhooks de las pasarelas e imagen del QR de cobro.</summary>
[Route("pagos")]
public class PagosController : Controller
{
    private const int MaximoCuerpoWebhook = 64 * 1024;
    private readonly ServicioPagos _pagos;

    public PagosController(ServicioPagos pagos) => _pagos = pagos;

    /// <summary>
    /// Notificación de la pasarela. Es anónima y sin token CSRF (la llama el servidor de la pasarela),
    /// por eso NADA se cree hasta verificar la firma criptográfica dentro de <see cref="ServicioPagos.ProcesarWebhookAsync"/>.
    /// </summary>
    [HttpPost("webhook/{proveedor}")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [RequestSizeLimit(MaximoCuerpoWebhook)]
    public async Task<IActionResult> Webhook(string proveedor, CancellationToken ct)
    {
        using var lector = new StreamReader(Request.Body, Encoding.UTF8);
        var cuerpo = await lector.ReadToEndAsync(ct);
        var r = await _pagos.ProcesarWebhookAsync(proveedor, Request.Headers, cuerpo, ct);
        return new ContentResult { StatusCode = r.Estado, Content = r.Cuerpo, ContentType = r.TipoContenido };
    }

    [HttpGet("qr")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Qr(CancellationToken ct)
    {
        var qr = await _pagos.ObtenerQrAsync(ct);
        return qr is null ? NotFound() : File(qr.Contenido, qr.TipoContenido);
    }
}
