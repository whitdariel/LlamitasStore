using LlamitasStore.Models.Entities;

namespace LlamitasStore.Services.Pagos;

/// <summary>Lo que la tienda le pide a la pasarela: cobrar un monto para un pedido.</summary>
public record SolicitudPago(
    int PagoId, string NumeroPedido, decimal MontoBs, string Descripcion,
    string UrlRetorno, string UrlCancelacion, string UrlWebhook, DateTime Expira, decimal BsPorUsdt)
{
    /// <summary>Monto en USDT redondeado hacia arriba a 2 decimales (la tienda nunca cobra de menos).</summary>
    public decimal MontoUsdt => BsPorUsdt > 0 ? Math.Ceiling(MontoBs / BsPorUsdt * 100m) / 100m : 0;
}

/// <summary>Sesión creada en la pasarela: a dónde mandar al cliente y con qué id la reconoceremos en el webhook.</summary>
public record SesionPago(string IdExterno, string UrlPago, decimal MontoExterno, string MonedaExterna);

public enum ResultadoPasarela { Aprobado, Rechazado, Expirado, Ignorado }

/// <summary>Notificación de la pasarela ya verificada (firma correcta y reciente).</summary>
public record EventoVerificado(
    string IdEvento, string Tipo, string IdExterno, ResultadoPasarela Resultado,
    decimal? Monto, string? Moneda, IReadOnlyDictionary<string, string> Detalles, string? Motivo);

/// <summary>Respuesta HTTP que la pasarela espera recibir del webhook.</summary>
public record RespuestaWebhook(int Estado, string Cuerpo, string TipoContenido = "application/json");

public class ErrorPasarela(string mensaje, Exception? interna = null) : Exception(mensaje, interna);

/// <summary>
/// Pasarela de pago en línea. Cada implementación:
/// 1) crea una sesión de cobro y devuelve la URL donde el cliente paga (la tarjeta se escribe ALLÍ, no en la tienda);
/// 2) verifica la firma de sus webhooks antes de que la tienda crea nada de lo que dicen.
/// </summary>
public interface IPasarelaPago
{
    /// <summary>Nombre corto que se guarda en Pago.Proveedor y aparece en la URL del webhook.</summary>
    string Proveedor { get; }
    MetodoPago Metodo { get; }
    bool EsPrueba { get; }

    Task<SesionPago> CrearSesionAsync(SolicitudPago solicitud, CancellationToken ct);

    /// <summary>null si la firma no es válida, el mensaje es viejo o está malformado.</summary>
    Task<EventoVerificado?> VerificarWebhookAsync(IHeaderDictionary cabeceras, string cuerpo, CancellationToken ct);

    RespuestaWebhook RespuestaOk { get; }
    RespuestaWebhook RespuestaError { get; }
}

/// <summary>Elige la pasarela activa para cada método según la configuración (Pagos:Tarjeta:Proveedor, Pagos:Cripto:Proveedor).</summary>
public class SelectorPasarelas
{
    private readonly IEnumerable<IPasarelaPago> _pasarelas;
    private readonly IConfiguration _config;

    public SelectorPasarelas(IEnumerable<IPasarelaPago> pasarelas, IConfiguration config)
    {
        _pasarelas = pasarelas;
        _config = config;
    }

    public IPasarelaPago? Para(MetodoPago metodo)
    {
        var clave = metodo switch { MetodoPago.Tarjeta => "Tarjeta", MetodoPago.Cripto => "Cripto", _ => null };
        if (clave is null) return null;
        var proveedor = _config[$"Pagos:{clave}:Proveedor"];
        if (string.IsNullOrWhiteSpace(proveedor) || proveedor == "ninguno") return null;
        return _pasarelas.FirstOrDefault(p => p.Metodo == metodo && p.Proveedor == proveedor);
    }

    public IPasarelaPago? PorNombre(string proveedor) =>
        _pasarelas.FirstOrDefault(p => string.Equals(p.Proveedor, proveedor, StringComparison.OrdinalIgnoreCase));
}
