using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LlamitasStore.Models.Entities;

namespace LlamitasStore.Services.Pagos;

/// <summary>
/// Pasarela SIMULADA para desarrollo y demos: se comporta como una real (página de pago propia,
/// webhook firmado con HMAC-SHA256, protección contra reenvíos) pero no mueve dinero.
/// Se reemplaza por una real cambiando Pagos:Tarjeta:Proveedor / Pagos:Cripto:Proveedor.
/// </summary>
public abstract class PasarelaPrueba : IPasarelaPago
{
    public const string CabeceraFirma = "X-Prueba-Firma";
    private static readonly TimeSpan Tolerancia = TimeSpan.FromMinutes(5);
    private static readonly byte[] SecretoGenerado = RandomNumberGenerator.GetBytes(32);

    private readonly byte[] _secreto;
    private readonly TimeProvider _reloj;

    protected PasarelaPrueba(IConfiguration config, TimeProvider reloj)
    {
        var secreto = config["Pagos:Prueba:SecretoWebhook"];
        _secreto = string.IsNullOrWhiteSpace(secreto) ? SecretoGenerado : Encoding.UTF8.GetBytes(secreto);
        _reloj = reloj;
    }

    public abstract string Proveedor { get; }
    public abstract MetodoPago Metodo { get; }
    public bool EsPrueba => true;

    public Task<SesionPago> CrearSesionAsync(SolicitudPago s, CancellationToken ct)
    {
        var id = "sim_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
        var (monto, moneda) = Metodo == MetodoPago.Cripto ? (s.MontoUsdt, "USDT") : (s.MontoBs, "BOB");
        if (monto <= 0) throw new ErrorPasarela("Falta configurar la tasa Bs./USDT.");
        return Task.FromResult(new SesionPago(id, $"/pasarela-prueba/{id}", monto, moneda));
    }

    /// <summary>Firma un evento como lo haría la pasarela: t=unix,v1=HMAC_SHA256(secreto, "t.cuerpo").</summary>
    public string Firmar(string cuerpo)
    {
        var t = _reloj.GetUtcNow().ToUnixTimeSeconds();
        return $"t={t},v1={Hmac(t, cuerpo)}";
    }

    public Task<EventoVerificado?> VerificarWebhookAsync(IHeaderDictionary cabeceras, string cuerpo, CancellationToken ct)
    {
        var partes = cabeceras[CabeceraFirma].ToString().Split(',')
            .Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0].Trim(), p => p[1].Trim());
        if (!partes.TryGetValue("t", out var tTexto) || !long.TryParse(tTexto, out var t) || !partes.TryGetValue("v1", out var firma))
            return Task.FromResult<EventoVerificado?>(null);

        // Mensajes de más de 5 minutos se rechazan: evita que alguien reenvíe un webhook viejo capturado.
        var antiguedad = _reloj.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(t);
        if (antiguedad.Duration() > Tolerancia) return Task.FromResult<EventoVerificado?>(null);

        var esperada = Encoding.ASCII.GetBytes(Hmac(t, cuerpo));
        if (!CryptographicOperations.FixedTimeEquals(esperada, Encoding.ASCII.GetBytes(firma)))
            return Task.FromResult<EventoVerificado?>(null);

        try
        {
            var e = JsonSerializer.Deserialize<EventoPrueba>(cuerpo, Json)!;
            var resultado = e.Tipo switch
            {
                "pago.aprobado" => ResultadoPasarela.Aprobado,
                "pago.rechazado" => ResultadoPasarela.Rechazado,
                "pago.expirado" => ResultadoPasarela.Expirado,
                _ => ResultadoPasarela.Ignorado
            };
            return Task.FromResult<EventoVerificado?>(new EventoVerificado(e.Id, e.Tipo, e.Sesion, resultado, e.Monto, e.Moneda,
                e.Detalles ?? new Dictionary<string, string>(), e.Motivo));
        }
        catch (JsonException)
        {
            return Task.FromResult<EventoVerificado?>(null);
        }
    }

    public RespuestaWebhook RespuestaOk => new(200, """{"recibido":true}""");
    public RespuestaWebhook RespuestaError => new(400, """{"recibido":false}""");

    private string Hmac(long t, string cuerpo) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(_secreto, Encoding.UTF8.GetBytes(t.ToString(CultureInfo.InvariantCulture) + "." + cuerpo)));

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public record EventoPrueba(string Id, string Tipo, string Sesion, decimal? Monto, string? Moneda,
        Dictionary<string, string>? Detalles, string? Motivo);
}

public sealed class PasarelaPruebaTarjeta(IConfiguration config, TimeProvider reloj) : PasarelaPrueba(config, reloj)
{
    public override string Proveedor => "prueba-tarjeta";
    public override MetodoPago Metodo => MetodoPago.Tarjeta;
}

public sealed class PasarelaPruebaCripto(IConfiguration config, TimeProvider reloj) : PasarelaPrueba(config, reloj)
{
    public override string Proveedor => "prueba-cripto";
    public override MetodoPago Metodo => MetodoPago.Cripto;
}
