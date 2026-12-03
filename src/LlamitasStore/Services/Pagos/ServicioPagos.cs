using LlamitasStore.Data;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services.Ventas;
using LlamitasStore.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace LlamitasStore.Services.Pagos;

public class OpcionesPagos
{
    /// <summary>Tiempo para pagar con tarjeta o cripto; después se cancela el pedido y se libera el stock.</summary>
    public int MinutosExpiracionEnLinea { get; set; } = 30;
    /// <summary>Tiempo para subir el comprobante de un pago por QR.</summary>
    public int HorasExpiracionQr { get; set; } = 24;
    public int ComprobanteMaximoMb { get; set; } = 5;
    /// <summary>URL pública de la tienda (https://…) para los webhooks. Vacío = la de la petición actual.</summary>
    public string? UrlPublica { get; set; }
}

public record ResultadoInicioPago(string? UrlPago, string? Error)
{
    public bool Exito => UrlPago is not null;
}

public record PagoPorRevisar(
    int PagoId, string NumeroPedido, string Cliente, string Email, MetodoPago Metodo, EstadoPago Estado,
    decimal Monto, string? Referencia, bool TieneComprobante, DateTime Fecha, EstadoPedido EstadoPedido);

public class ServicioPagos
{
    public static readonly MetodoPago[] MetodosEnLinea = [MetodoPago.Tarjeta, MetodoPago.Cripto];
    public static readonly MetodoPago[] MetodosConComprobante = [MetodoPago.Qr, MetodoPago.Transferencia];

    private readonly AppDbContext _db;
    private readonly SelectorPasarelas _pasarelas;
    private readonly CifradorPagos _cifrador;
    private readonly ServicioPedidos _pedidos;
    private readonly AjustesTienda _ajustes;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _reloj;
    private readonly OpcionesPagos _opciones;
    private readonly ILogger<ServicioPagos> _logger;

    public ServicioPagos(AppDbContext db, SelectorPasarelas pasarelas, CifradorPagos cifrador, ServicioPedidos pedidos,
        AjustesTienda ajustes, IMemoryCache cache, TimeProvider reloj, IOptions<OpcionesPagos> opciones, ILogger<ServicioPagos> logger)
    {
        _db = db;
        _pasarelas = pasarelas;
        _cifrador = cifrador;
        _pedidos = pedidos;
        _ajustes = ajustes;
        _cache = cache;
        _reloj = reloj;
        _opciones = opciones.Value;
        _logger = logger;
    }

    public OpcionesPagos Opciones => _opciones;
    private DateTime Ahora => _reloj.GetUtcNow().UtcDateTime;

    // ===================== Métodos disponibles =====================

    public async Task<IReadOnlySet<MetodoPago>> MetodosDisponiblesAsync(CancellationToken ct = default)
    {
        var metodos = new HashSet<MetodoPago> { MetodoPago.ContraEntrega, MetodoPago.Transferencia };
        if (_pasarelas.Para(MetodoPago.Tarjeta) is not null) metodos.Add(MetodoPago.Tarjeta);
        if (_pasarelas.Para(MetodoPago.Cripto) is not null && _ajustes.ObtenerDecimal(ClavesAjuste.BsPorUsdt) > 0) metodos.Add(MetodoPago.Cripto);
        if (await TieneQrAsync(ct)) metodos.Add(MetodoPago.Qr);
        return metodos;
    }

    public bool EsPrueba(MetodoPago metodo) => _pasarelas.Para(metodo)?.EsPrueba == true;

    private async Task<bool> TieneQrAsync(CancellationToken ct) =>
        await _cache.GetOrCreateAsync("tienda-tiene-qr", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await _db.ArchivosTienda.AnyAsync(a => a.Clave == ClavesArchivo.QrCobro, ct);
        });

    public Task<ArchivoTienda?> ObtenerQrAsync(CancellationToken ct = default) =>
        _db.ArchivosTienda.AsNoTracking().FirstOrDefaultAsync(a => a.Clave == ClavesArchivo.QrCobro, ct);

    public async Task<string?> GuardarQrAsync(IFormFile archivo, CancellationToken ct = default)
    {
        var (contenido, tipo, error) = await ValidadorArchivos.LeerAsync(archivo, 2, soloImagen: true, ct);
        if (error is not null) return error;
        var qr = await _db.ArchivosTienda.FindAsync([ClavesArchivo.QrCobro], ct);
        if (qr is null) _db.ArchivosTienda.Add(qr = new ArchivoTienda { Clave = ClavesArchivo.QrCobro });
        qr.Contenido = contenido!;
        qr.TipoContenido = tipo!;
        qr.Fecha = Ahora;
        await _db.SaveChangesAsync(ct);
        _cache.Remove("tienda-tiene-qr");
        return null;
    }

    public async Task<EstadoPagoVm> ArmarEstadoAsync(Pedido pedido, CancellationToken ct = default) =>
        new(pedido, pedido.Pagos.OrderByDescending(p => p.Fecha).ThenByDescending(p => p.Id).FirstOrDefault(),
            pedido.Estado == EstadoPedido.Pendiente ? Vencimiento(pedido) : null,
            await TieneQrAsync(ct), _ajustes.Obtener(ClavesAjuste.InstruccionesQr), _ajustes.Obtener(ClavesAjuste.DatosTransferencia),
            _pasarelas.Para(pedido.MetodoPago) is not null, EsPrueba(pedido.MetodoPago));

    public string UrlBase(HttpRequest request) =>
        string.IsNullOrWhiteSpace(_opciones.UrlPublica) ? $"{request.Scheme}://{request.Host}" : _opciones.UrlPublica.TrimEnd('/');

    /// <summary>Fecha límite para pagar un pedido según su método (null = sin vencimiento automático).</summary>
    public DateTime? Vencimiento(Pedido pedido) => pedido.MetodoPago switch
    {
        MetodoPago.Tarjeta or MetodoPago.Cripto => pedido.Fecha.AddMinutes(_opciones.MinutosExpiracionEnLinea),
        MetodoPago.Qr => pedido.Fecha.AddHours(_opciones.HorasExpiracionQr),
        _ => null
    };

    // ===================== Pago en línea (tarjeta / cripto) =====================

    /// <summary>
    /// Crea un intento de pago en la pasarela y devuelve la URL donde el cliente paga.
    /// Si había un intento anterior sin terminar, queda reemplazado (si igual llega a pagarse, se acepta igual).
    /// </summary>
    public async Task<ResultadoInicioPago> IniciarPagoEnLineaAsync(int usuarioId, string numero, string urlBase, CancellationToken ct = default)
    {
        numero = ServicioPedidos.NormalizarNumero(numero);
        var pedido = await _db.Pedidos.Include(p => p.Pagos)
            .FirstOrDefaultAsync(p => p.Numero == numero && p.UsuarioId == usuarioId, ct);
        if (pedido is null) return new(null, "No encontramos el pedido.");
        if (!MetodosEnLinea.Contains(pedido.MetodoPago)) return new(null, "Este pedido no se paga en línea.");
        if (pedido.Pagos.Any(p => p.Estado == EstadoPago.Confirmado)) return new(null, "Este pedido ya está pagado.");
        if (pedido.Estado != EstadoPedido.Pendiente) return new(null, "Este pedido ya no admite pagos.");

        var vence = Vencimiento(pedido)!.Value;
        if (vence <= Ahora.AddMinutes(1)) return new(null, "Se agotó el tiempo para pagar este pedido.");

        var pasarela = _pasarelas.Para(pedido.MetodoPago);
        if (pasarela is null) return new(null, "Este método de pago no está disponible en este momento.");

        foreach (var anterior in pedido.Pagos.Where(p => p.Estado == EstadoPago.Pendiente))
        {
            anterior.Estado = EstadoPago.Rechazado;
            anterior.MotivoRechazo ??= "Reemplazado por un nuevo intento de pago.";
        }
        var pago = new Pago
        {
            PedidoId = pedido.Id, Metodo = pedido.MetodoPago, Estado = EstadoPago.Pendiente, Monto = pedido.Total,
            Fecha = Ahora, Proveedor = pasarela.Proveedor, FechaExpiracion = vence
        };
        _db.Pagos.Add(pago);
        await _db.SaveChangesAsync(ct);

        var url = urlBase.TrimEnd('/');
        var solicitud = new SolicitudPago(pago.Id, pedido.Numero, pedido.Total, $"{_ajustes.NombreTienda} - pedido {pedido.Numero}",
            $"{url}/checkout/confirmado/{pedido.Numero}", $"{url}/checkout/confirmado/{pedido.Numero}",
            $"{url}/pagos/webhook/{pasarela.Proveedor}", vence, _ajustes.ObtenerDecimal(ClavesAjuste.BsPorUsdt));
        try
        {
            var sesion = await pasarela.CrearSesionAsync(solicitud, ct);
            pago.IdExterno = sesion.IdExterno;
            pago.MontoExterno = sesion.MontoExterno;
            pago.MonedaExterna = sesion.MonedaExterna;
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Pago {Pago} del pedido {Numero} iniciado en {Proveedor}", pago.Id, pedido.Numero, pasarela.Proveedor);
            return new(sesion.UrlPago, null);
        }
        catch (ErrorPasarela e)
        {
            _logger.LogWarning(e, "No se pudo iniciar el pago {Pago} en {Proveedor}", pago.Id, pasarela.Proveedor);
            pago.Estado = EstadoPago.Rechazado;
            pago.MotivoRechazo = "No se pudo conectar con la pasarela de pago.";
            await _db.SaveChangesAsync(ct);
            return new(null, "No pudimos conectar con la pasarela de pago. Intenta de nuevo en unos minutos.");
        }
    }

    /// <summary>
    /// Procesa la notificación de una pasarela. Solo se cree lo que trae firma válida; cada evento se procesa una única vez;
    /// el monto y la moneda deben coincidir con lo que se pidió cobrar.
    /// </summary>
    public async Task<RespuestaWebhook> ProcesarWebhookAsync(string proveedor, IHeaderDictionary cabeceras, string cuerpo, CancellationToken ct = default)
    {
        var pasarela = _pasarelas.PorNombre(proveedor);
        if (pasarela is null) return new RespuestaWebhook(404, "{}");

        var evento = await pasarela.VerificarWebhookAsync(cabeceras, cuerpo, ct);
        if (evento is null)
        {
            _logger.LogWarning("Webhook de {Proveedor} rechazado: firma inválida o vencida", proveedor);
            return pasarela.RespuestaError;
        }

        // La pasarela puede reenviar el mismo evento: se responde OK sin repetir nada.
        if (await _db.EventosPago.AnyAsync(e => e.Proveedor == pasarela.Proveedor && e.IdEvento == evento.IdEvento, ct))
            return pasarela.RespuestaOk;

        try
        {
            await _db.EnTransaccionAsync(async c =>
            {
                var pago = await _db.Pagos.Include(p => p.Pedido).ThenInclude(p => p.Pagos)
                    .FirstOrDefaultAsync(p => p.Proveedor == pasarela.Proveedor && p.IdExterno == evento.IdExterno, c);

                _db.EventosPago.Add(new EventoPago
                {
                    Proveedor = pasarela.Proveedor, IdEvento = evento.IdEvento, Tipo = evento.Tipo,
                    PagoId = pago?.Id, CuerpoCifrado = _cifrador.Cifrar(cuerpo), Fecha = Ahora
                });

                if (pago is null)
                    _logger.LogWarning("Webhook {Evento} de {Proveedor} para un pago desconocido ({Externo})", evento.IdEvento, proveedor, evento.IdExterno);
                else
                    AplicarEvento(pago, evento);

                await _db.SaveChangesAsync(c);
                return true;
            }, ct);
        }
        catch (DbUpdateException)
        {
            // Dos entregas simultáneas del mismo evento: el índice único deja pasar solo una.
            _db.ChangeTracker.Clear();
            if (!await _db.EventosPago.AnyAsync(e => e.Proveedor == pasarela.Proveedor && e.IdEvento == evento.IdEvento, ct)) throw;
        }
        return pasarela.RespuestaOk;
    }

    private void AplicarEvento(Pago pago, EventoVerificado evento)
    {
        var pedido = pago.Pedido;
        switch (evento.Resultado)
        {
            case ResultadoPasarela.Aprobado:
                if (pago.Estado == EstadoPago.Confirmado) return;
                if (evento.Monto is not null && (evento.Monto != pago.MontoExterno ||
                    !string.Equals(evento.Moneda, pago.MonedaExterna, StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogError("Pago {Pago}: la pasarela informó {Monto} {Moneda} pero se esperaba {Esperado} {MonedaEsperada}",
                        pago.Id, evento.Monto, evento.Moneda, pago.MontoExterno, pago.MonedaExterna);
                    pago.Estado = EstadoPago.EnRevision;
                    pago.MotivoRechazo = $"Monto recibido ({evento.Monto} {evento.Moneda}) distinto del esperado. Revisar manualmente.";
                    return;
                }
                pago.Estado = EstadoPago.Confirmado;
                pago.FechaConfirmacion = Ahora;
                pago.MotivoRechazo = null;
                pago.DatosCifrados = _cifrador.CifrarJson(evento.Detalles);
                foreach (var otro in pedido.Pagos.Where(p => p.Id != pago.Id && p.Estado == EstadoPago.Pendiente))
                {
                    otro.Estado = EstadoPago.Rechazado;
                    otro.MotivoRechazo ??= "Reemplazado por un pago aprobado.";
                }
                if (pedido.Estado == EstadoPedido.Pendiente)
                    MarcarPedidoPagado(pedido, $"Pago aprobado ({TextosPedido.Metodo(pago.Metodo)}).", null);
                else if (pedido.Estado == EstadoPedido.Cancelado)
                {
                    // El cliente pagó cuando el pedido ya había vencido: el dinero entró y hay que devolverlo.
                    pedido.Historial.Add(new PedidoEstadoHistorial { Estado = EstadoPedido.Cancelado, Fecha = Ahora,
                        Comentario = "Se recibió un pago después de la cancelación: corresponde reembolso." });
                    _logger.LogWarning("Pago {Pago} aprobado para el pedido cancelado {Numero}: requiere reembolso", pago.Id, pedido.Numero);
                }
                break;

            case ResultadoPasarela.Rechazado or ResultadoPasarela.Expirado:
                if (pago.Estado != EstadoPago.Pendiente) return;
                pago.Estado = EstadoPago.Rechazado;
                pago.MotivoRechazo = evento.Motivo ?? (evento.Resultado == ResultadoPasarela.Expirado ? "La sesión de pago expiró." : "El pago fue rechazado.");
                pago.DatosCifrados = _cifrador.CifrarJson(evento.Detalles);
                break;
        }
    }

    private void MarcarPedidoPagado(Pedido pedido, string comentario, int? usuarioId)
    {
        pedido.Estado = EstadoPedido.Confirmado;
        pedido.FechaActualizacion = Ahora;
        pedido.Historial.Add(new PedidoEstadoHistorial { Estado = EstadoPedido.Confirmado, Comentario = comentario, UsuarioId = usuarioId, Fecha = Ahora });
        _db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = pedido.UsuarioId, Titulo = $"Pago recibido: pedido {pedido.Numero}",
            Mensaje = "Confirmamos tu pago. Ya estamos preparando tu pedido.", Url = $"/cuenta/pedidos/{pedido.Numero}", Fecha = Ahora
        });
    }

    // ===================== Comprobantes (QR / transferencia) =====================

    public async Task<string?> SubirComprobanteAsync(int usuarioId, string numero, IFormFile archivo, string? referencia, CancellationToken ct = default)
    {
        numero = ServicioPedidos.NormalizarNumero(numero);
        var pedido = await _db.Pedidos.Include(p => p.Pagos).ThenInclude(p => p.Comprobante)
            .FirstOrDefaultAsync(p => p.Numero == numero && p.UsuarioId == usuarioId, ct);
        if (pedido is null) return "No encontramos el pedido.";
        if (!MetodosConComprobante.Contains(pedido.MetodoPago)) return "Este pedido no usa comprobante de pago.";
        if (pedido.Estado == EstadoPedido.Cancelado) return "El pedido está cancelado.";
        if (pedido.Pagos.Any(p => p.Estado == EstadoPago.Confirmado)) return "Este pedido ya está pagado.";

        var (contenido, tipo, error) = await ValidadorArchivos.LeerAsync(archivo, _opciones.ComprobanteMaximoMb, soloImagen: false, ct);
        if (error is not null) return error;

        var pago = pedido.Pagos.OrderByDescending(p => p.Fecha).FirstOrDefault(p => p.Estado is EstadoPago.Pendiente or EstadoPago.EnRevision);
        if (pago is null)
        {
            // El anterior fue rechazado por el personal: se registra un nuevo intento con el nuevo comprobante.
            pago = new Pago { PedidoId = pedido.Id, Metodo = pedido.MetodoPago, Monto = pedido.Total, Fecha = Ahora };
            pedido.Pagos.Add(pago);
        }

        pago.Comprobante ??= new ComprobantePago();
        pago.Comprobante.ContenidoCifrado = _cifrador.CifrarArchivo(contenido!);
        pago.Comprobante.TipoContenido = tipo!;
        pago.Comprobante.Tamano = contenido!.Length;
        pago.Comprobante.Fecha = Ahora;
        pago.Estado = EstadoPago.EnRevision;
        pago.MotivoRechazo = null;
        if (!string.IsNullOrWhiteSpace(referencia)) pago.Referencia = referencia.Trim();

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Comprobante subido para el pedido {Numero} (pago {Pago})", pedido.Numero, pago.Id);
        return null;
    }

    // ===================== Panel del personal =====================

    public Task<List<PagoPorRevisar>> ListarPorRevisarAsync(bool incluirContraEntrega, CancellationToken ct = default) =>
        _db.Pagos.AsNoTracking()
            .Where(p => (p.Estado == EstadoPago.EnRevision || p.Estado == EstadoPago.Pendiente)
                        && p.Pedido.Estado != EstadoPedido.Cancelado
                        && p.Metodo != MetodoPago.Tarjeta && p.Metodo != MetodoPago.Cripto
                        && (incluirContraEntrega || p.Metodo != MetodoPago.ContraEntrega))
            .OrderByDescending(p => p.Estado == EstadoPago.EnRevision).ThenBy(p => p.Fecha)
            .Select(p => new PagoPorRevisar(p.Id, p.Pedido.Numero, p.Pedido.Usuario.Nombre + " " + p.Pedido.Usuario.Apellido,
                p.Pedido.Usuario.Email!, p.Metodo, p.Estado, p.Monto, p.Referencia, p.Comprobante != null, p.Fecha, p.Pedido.Estado))
            .Take(200)
            .ToListAsync(ct);

    /// <summary>Pagos aprobados en pedidos cancelados (llegaron tarde): hay que devolver el dinero.</summary>
    public Task<List<PagoPorRevisar>> ListarPorReembolsarAsync(CancellationToken ct = default) =>
        _db.Pagos.AsNoTracking()
            .Where(p => p.Estado == EstadoPago.Confirmado && p.Pedido.Estado == EstadoPedido.Cancelado)
            .OrderBy(p => p.FechaConfirmacion)
            .Select(p => new PagoPorRevisar(p.Id, p.Pedido.Numero, p.Pedido.Usuario.Nombre + " " + p.Pedido.Usuario.Apellido,
                p.Pedido.Usuario.Email!, p.Metodo, p.Estado, p.Monto, p.Referencia, p.Comprobante != null, p.Fecha, p.Pedido.Estado))
            .ToListAsync(ct);

    public async Task<string?> ConfirmarManualAsync(int pagoId, int personalId, CancellationToken ct = default)
    {
        var pago = await _db.Pagos.Include(p => p.Pedido).FirstOrDefaultAsync(p => p.Id == pagoId, ct);
        if (pago is null) return "Pago no encontrado.";
        if (MetodosEnLinea.Contains(pago.Metodo) && pago.Estado != EstadoPago.EnRevision)
            return "Los pagos con tarjeta o cripto los confirma la pasarela.";
        if (pago.Estado is not (EstadoPago.Pendiente or EstadoPago.EnRevision)) return "Este pago ya fue procesado.";
        if (pago.Pedido.Estado == EstadoPedido.Cancelado) return "El pedido está cancelado.";

        pago.Estado = EstadoPago.Confirmado;
        pago.FechaConfirmacion = Ahora;
        pago.ConfirmadoPorId = personalId;
        pago.MotivoRechazo = null;
        if (pago.Pedido.Estado == EstadoPedido.Pendiente)
            MarcarPedidoPagado(pago.Pedido, $"Pago verificado por el personal ({TextosPedido.Metodo(pago.Metodo)}).", personalId);
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Pago {Pago} confirmado manualmente por {Usuario}", pagoId, personalId);
        return null;
    }

    public async Task<string?> RechazarManualAsync(int pagoId, int personalId, string motivo, CancellationToken ct = default)
    {
        var pago = await _db.Pagos.Include(p => p.Pedido).FirstOrDefaultAsync(p => p.Id == pagoId, ct);
        if (pago is null) return "Pago no encontrado.";
        if (pago.Estado is not (EstadoPago.Pendiente or EstadoPago.EnRevision)) return "Este pago ya fue procesado.";

        pago.Estado = EstadoPago.Rechazado;
        pago.MotivoRechazo = motivo.Trim();
        pago.ConfirmadoPorId = personalId;
        _db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = pago.Pedido.UsuarioId, Titulo = $"Revisa el pago del pedido {pago.Pedido.Numero}",
            Mensaje = $"No pudimos validar tu comprobante: {pago.MotivoRechazo}", Url = $"/cuenta/pedidos/{pago.Pedido.Numero}", Fecha = Ahora
        });
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Pago {Pago} rechazado por {Usuario}", pagoId, personalId);
        return null;
    }

    public async Task<(byte[] Contenido, string Tipo, string Numero)?> ObtenerComprobanteAsync(int pagoId, CancellationToken ct = default)
    {
        var c = await _db.ComprobantesPago.AsNoTracking()
            .Where(x => x.PagoId == pagoId)
            .Select(x => new { x.ContenidoCifrado, x.TipoContenido, x.Pago.Pedido.Numero })
            .FirstOrDefaultAsync(ct);
        if (c is null) return null;
        return (_cifrador.DescifrarArchivo(c.ContenidoCifrado), c.TipoContenido, c.Numero);
    }

    /// <summary>Marca/últimos 4 dígitos u otros datos de la pasarela, descifrados (solo para el personal).</summary>
    public Dictionary<string, string>? DetallesDescifrados(Pago pago) => _cifrador.DescifrarDiccionario(pago.DatosCifrados);

    // ===================== Vencimientos =====================

    /// <summary>
    /// Cancela los pedidos cuyo plazo de pago venció (tarjeta/cripto sin pagar, QR sin comprobante)
    /// y devuelve su stock. Lo ejecuta <see cref="VencimientoPagos"/> cada minuto.
    /// </summary>
    public async Task<int> CancelarVencidosAsync(CancellationToken ct = default)
    {
        var limiteEnLinea = Ahora.AddMinutes(-_opciones.MinutosExpiracionEnLinea);
        var limiteQr = Ahora.AddHours(-_opciones.HorasExpiracionQr);
        var candidatos = await _db.Pedidos.AsNoTracking()
            .Where(p => p.Estado == EstadoPedido.Pendiente
                        && !p.Pagos.Any(x => x.Estado == EstadoPago.Confirmado || x.Estado == EstadoPago.EnRevision)
                        && (((p.MetodoPago == MetodoPago.Tarjeta || p.MetodoPago == MetodoPago.Cripto) && p.Fecha < limiteEnLinea)
                            || (p.MetodoPago == MetodoPago.Qr && p.Fecha < limiteQr)))
            .Select(p => p.Id)
            .Take(50)
            .ToListAsync(ct);

        var cancelados = 0;
        foreach (var id in candidatos)
        {
            try
            {
                var ok = await _db.EnTransaccionAsync(async c =>
                {
                    var pedido = await _db.Pedidos.Include(p => p.Detalles).Include(p => p.Pagos)
                        .FirstOrDefaultAsync(p => p.Id == id && p.Estado == EstadoPedido.Pendiente, c);
                    if (pedido is null || pedido.Pagos.Any(x => x.Estado is EstadoPago.Confirmado or EstadoPago.EnRevision)) return false;

                    await _pedidos.DevolverStockAsync(pedido, null, "Pago no recibido a tiempo", c);
                    pedido.Estado = EstadoPedido.Cancelado;
                    pedido.FechaActualizacion = Ahora;
                    pedido.Historial.Add(new PedidoEstadoHistorial { Estado = EstadoPedido.Cancelado, Fecha = Ahora,
                        Comentario = "Cancelado automáticamente: no se recibió el pago a tiempo." });
                    foreach (var pago in pedido.Pagos.Where(x => x.Estado == EstadoPago.Pendiente))
                    {
                        pago.Estado = EstadoPago.Rechazado;
                        pago.MotivoRechazo ??= "Tiempo de pago agotado.";
                    }
                    _db.Notificaciones.Add(new Notificacion
                    {
                        UsuarioId = pedido.UsuarioId, Titulo = $"Pedido {pedido.Numero} cancelado",
                        Mensaje = "No recibimos el pago a tiempo y liberamos los productos. Puedes volver a comprarlos cuando quieras.",
                        Url = $"/cuenta/pedidos/{pedido.Numero}", Fecha = Ahora
                    });
                    await _db.SaveChangesAsync(c);
                    return true;
                }, ct);
                if (ok) cancelados++;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _db.ChangeTracker.Clear();
                _logger.LogError(e, "No se pudo cancelar el pedido vencido {Pedido}", id);
            }
        }
        if (cancelados > 0) _logger.LogInformation("{Cantidad} pedido(s) cancelados por falta de pago", cancelados);
        return cancelados;
    }
}

/// <summary>Revisa cada minuto los pedidos con el plazo de pago vencido.</summary>
public class VencimientoPagos(IServiceScopeFactory scopes, ILogger<VencimientoPagos> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ServicioPagos>().CancelarVencidosAsync(ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Error revisando pagos vencidos");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
