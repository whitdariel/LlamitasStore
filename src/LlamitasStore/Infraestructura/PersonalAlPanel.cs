using LlamitasStore.Models.Entities;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace LlamitasStore.Infraestructura;

/// <summary>
/// Las cuentas del personal (administrador/vendedor) no navegan la tienda como clientes:
/// cualquier página de la tienda (inicio, catálogo, carrito, checkout, "mi cuenta"…) los lleva al panel /admin.
/// Siguen disponibles: el panel, seguridad de la cuenta, cerrar sesión, errores, webhooks y archivos estáticos.
/// </summary>
public static class PersonalAlPanel
{
    private static readonly string[] Permitidas =
        ["/admin", "/cuenta/seguridad", "/cuenta/logout", "/cuenta/acceso-denegado", "/error", "/pagos", "/pasarela-prueba"];

    public static IApplicationBuilder UsePersonalAlPanel(this IApplicationBuilder app) => app.Use(async (ctx, siguiente) =>
    {
        var usuario = ctx.User;
        if (HttpMethods.IsGet(ctx.Request.Method)
            && usuario.Identity?.IsAuthenticated == true
            && (usuario.IsInRole(Roles.Administrador) || usuario.IsInRole(Roles.Vendedor))
            && ctx.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null
            && !Permitidas.Any(p => ctx.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)))
        {
            ctx.Response.Redirect("/admin");
            return;
        }
        await siguiente();
    });
}
