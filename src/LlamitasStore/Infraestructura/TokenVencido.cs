using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace LlamitasStore.Infraestructura;

/// <summary>
/// Si un formulario llega con el token CSRF vencido (página abierta antes de reiniciar la app, sesión cambiada en otra pestaña…),
/// en vez de una página "HTTP ERROR 400" en blanco se vuelve a la misma página con un aviso para reenviarlo.
/// La protección no se debilita: el envío igual se rechaza.
/// </summary>
public class TokenVencidoFiltro(ITempDataDictionaryFactory tempData) : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext contexto)
    {
        if (contexto.Result is not IAntiforgeryValidationFailedResult) return;

        var peticion = contexto.HttpContext.Request;
        if (peticion.Path.StartsWithSegments("/pagos/webhook")) return;

        // La petición se cortó antes de la acción: el filtro que guarda TempData no corre, así que se guarda aquí.
        var datos = tempData.GetTempData(contexto.HttpContext);
        datos["Error"] = "La página estaba abierta desde hace rato y venció por seguridad. Revisa los datos y vuelve a enviarla.";
        datos.Save();
        // Volver a la página que mostró el formulario (solo si es de este mismo sitio); si no, a la ruta pedida.
        var destino = peticion.PathBase + peticion.Path + peticion.QueryString;
        if (Uri.TryCreate(peticion.Headers.Referer.ToString(), UriKind.Absolute, out var origen)
            && string.Equals(origen.Authority, peticion.Host.Value, StringComparison.OrdinalIgnoreCase))
            destino = origen.PathAndQuery;
        contexto.Result = new LocalRedirectResult(destino);
    }

    public void OnResultExecuted(ResultExecutedContext contexto) { }
}
