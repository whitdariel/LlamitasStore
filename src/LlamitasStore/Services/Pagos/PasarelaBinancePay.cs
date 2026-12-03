using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LlamitasStore.Models.Entities;
using Microsoft.Extensions.Caching.Memory;

namespace LlamitasStore.Services.Pagos;

/// <summary>
/// Binance Pay (cobro en USDT). Se activa con Pagos:Cripto:Proveedor = "binancepay" y las claves
/// Pagos:BinancePay:ApiKey / SecretKey de una cuenta Binance Merchant (guardarlas con user-secrets).
/// - Las peticiones a Binance se firman con HMAC-SHA512 (cabeceras BinancePay-*).
/// - Los webhooks se verifican con la clave pública RSA de Binance (SHA256withRSA) antes de creer su contenido.
/// </summary>
public sealed class PasarelaBinancePay : IPasarelaPago
{
    private static readonly TimeSpan Tolerancia = TimeSpan.FromMinutes(5);
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _reloj;
    private readonly ILogger<PasarelaBinancePay> _logger;

    public PasarelaBinancePay(HttpClient http, IConfiguration config, IMemoryCache cache, TimeProvider reloj, ILogger<PasarelaBinancePay> logger)
    {
        _http = http;
        _config = config;
        _cache = cache;
        _reloj = reloj;
        _logger = logger;
        _http.BaseAddress ??= new Uri(config["Pagos:BinancePay:UrlBase"] ?? "https://bpay.binanceapi.com");
        _http.Timeout = TimeSpan.FromSeconds(15);
    }

    public string Proveedor => "binancepay";
    public MetodoPago Metodo => MetodoPago.Cripto;
    public bool EsPrueba => false;

    private string ApiKey => _config["Pagos:BinancePay:ApiKey"] ?? throw new ErrorPasarela("Falta Pagos:BinancePay:ApiKey.");
    private string SecretKey => _config["Pagos:BinancePay:SecretKey"] ?? throw new ErrorPasarela("Falta Pagos:BinancePay:SecretKey.");

    public async Task<SesionPago> CrearSesionAsync(SolicitudPago s, CancellationToken ct)
    {
        if (s.MontoUsdt <= 0) throw new ErrorPasarela("Falta configurar la tasa Bs./USDT.");
        // merchantTradeNo: solo letras y números, máximo 32. Uno por intento de pago.
        var numeroComercio = $"LSP{s.PagoId:D10}";
        var cuerpo = new JsonObject
        {
            ["env"] = new JsonObject { ["terminalType"] = "WEB" },
            ["merchantTradeNo"] = numeroComercio,
            ["orderAmount"] = s.MontoUsdt,
            ["currency"] = "USDT",
            ["description"] = s.Descripcion,
            ["goodsDetails"] = new JsonArray(new JsonObject
            {
                ["goodsType"] = "02", ["goodsCategory"] = "Z000",
                ["referenceGoodsId"] = s.NumeroPedido, ["goodsName"] = s.Descripcion
            }),
            ["returnUrl"] = s.UrlRetorno,
            ["cancelUrl"] = s.UrlCancelacion,
            ["webhookUrl"] = s.UrlWebhook,
            ["orderExpireTime"] = new DateTimeOffset(s.Expira, TimeSpan.Zero).ToUnixTimeMilliseconds()
        }.ToJsonString();

        var respuesta = await EnviarAsync("/binancepay/openapi/v3/order", cuerpo, ct);
        var datos = respuesta["data"];
        var url = datos?["checkoutUrl"]?.GetValue<string>() ?? datos?["universalUrl"]?.GetValue<string>();
        if (url is null || !url.StartsWith("https://", StringComparison.Ordinal))
            throw new ErrorPasarela("Binance Pay no devolvió una URL de pago.");
        return new SesionPago(numeroComercio, url, s.MontoUsdt, "USDT");
    }

    public async Task<EventoVerificado?> VerificarWebhookAsync(IHeaderDictionary cabeceras, string cuerpo, CancellationToken ct)
    {
        var timestamp = cabeceras["BinancePay-Timestamp"].ToString();
        var nonce = cabeceras["BinancePay-Nonce"].ToString();
        var firma = cabeceras["BinancePay-Signature"].ToString();
        var serie = cabeceras["BinancePay-Certificate-SN"].ToString();
        if (!long.TryParse(timestamp, out var ms) || nonce.Length == 0 || firma.Length == 0) return null;
        if ((_reloj.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(ms)).Duration() > Tolerancia) return null;

        try
        {
            var clavePublica = await ClavePublicaAsync(serie, ct);
            if (clavePublica is null) return null;
            using var rsa = RSA.Create();
            rsa.ImportFromPem(clavePublica);
            var mensaje = Encoding.UTF8.GetBytes($"{timestamp}\n{nonce}\n{cuerpo}\n");
            if (!rsa.VerifyData(mensaje, Convert.FromBase64String(firma), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                return null;

            var raiz = JsonNode.Parse(cuerpo)!;
            var tipo = raiz["bizType"]?.GetValue<string>() ?? "";
            var estado = raiz["bizStatus"]?.GetValue<string>() ?? "";
            var idBiz = raiz["bizIdStr"]?.GetValue<string>() ?? raiz["bizId"]?.ToString() ?? "";
            var datos = JsonNode.Parse(raiz["data"]?.GetValue<string>() ?? "{}")!;
            var numeroComercio = datos["merchantTradeNo"]?.GetValue<string>() ?? "";

            var resultado = (tipo, estado) switch
            {
                ("PAY", "PAY_SUCCESS") => ResultadoPasarela.Aprobado,
                ("PAY", "PAY_CLOSED") => ResultadoPasarela.Expirado,
                _ => ResultadoPasarela.Ignorado
            };
            var detalles = new Dictionary<string, string>
            {
                ["transaccion"] = datos["transactionId"]?.ToString() ?? "",
                ["pagador"] = datos["openUserId"]?.ToString() ?? "",
                ["moneda_pagada"] = datos["paymentInfo"]?["payMethod"]?.ToString() ?? ""
            };
            decimal? monto = decimal.TryParse(datos["totalFee"]?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var m) ? m : null;
            return new EventoVerificado($"{idBiz}:{estado}", $"{tipo}.{estado}", numeroComercio, resultado,
                monto, datos["currency"]?.ToString(), detalles, resultado == ResultadoPasarela.Expirado ? "La orden de Binance Pay se cerró sin pago." : null);
        }
        catch (Exception e) when (e is FormatException or JsonException or CryptographicException or InvalidOperationException or ErrorPasarela)
        {
            _logger.LogWarning(e, "Webhook de Binance Pay inválido");
            return null;
        }
    }

    public RespuestaWebhook RespuestaOk => new(200, """{"returnCode":"SUCCESS","returnMessage":null}""");
    public RespuestaWebhook RespuestaError => new(400, """{"returnCode":"FAIL","returnMessage":"invalid"}""");

    /// <summary>Claves públicas de Binance para verificar webhooks (se piden firmadas y se guardan 1 hora).</summary>
    private async Task<string?> ClavePublicaAsync(string serie, CancellationToken ct)
    {
        var claves = await _cache.GetOrCreateAsync("binancepay-certificados", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var r = await EnviarAsync("/binancepay/openapi/certificates", "{}", ct);
            return (r["data"]?.AsArray() ?? [])
                .Where(c => c is not null)
                .ToDictionary(c => c!["certSerial"]!.GetValue<string>(), c => c!["certPublic"]!.GetValue<string>());
        });
        if (claves is null || claves.Count == 0) return null;
        return string.IsNullOrEmpty(serie) ? claves.Values.First() : claves.GetValueOrDefault(serie);
    }

    private async Task<JsonNode> EnviarAsync(string ruta, string cuerpo, CancellationToken ct)
    {
        var timestamp = _reloj.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var nonce = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var firma = Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(SecretKey),
            Encoding.UTF8.GetBytes($"{timestamp}\n{nonce}\n{cuerpo}\n")));

        using var peticion = new HttpRequestMessage(HttpMethod.Post, ruta) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };
        peticion.Headers.Add("BinancePay-Timestamp", timestamp);
        peticion.Headers.Add("BinancePay-Nonce", nonce);
        peticion.Headers.Add("BinancePay-Certificate-SN", ApiKey);
        peticion.Headers.Add("BinancePay-Signature", firma);

        try
        {
            using var respuesta = await _http.SendAsync(peticion, ct);
            var texto = await respuesta.Content.ReadAsStringAsync(ct);
            var json = JsonNode.Parse(texto);
            if (!respuesta.IsSuccessStatusCode || json?["status"]?.GetValue<string>() != "SUCCESS")
            {
                _logger.LogWarning("Binance Pay respondió {Estado}: {Codigo} {Mensaje}", (int)respuesta.StatusCode,
                    json?["code"]?.ToString(), json?["errorMessage"]?.ToString());
                throw new ErrorPasarela("Binance Pay rechazó la solicitud.");
            }
            return json!;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new ErrorPasarela("No se pudo contactar a Binance Pay.", e);
        }
    }
}
