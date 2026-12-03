using System.Globalization;
using System.Text;
using LlamitasStore.Data;
using LlamitasStore.Models.Entities;
using LlamitasStore.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LlamitasStore.Services.Reportes;

public enum Periodo { Dia, Semana, Mes }

public record RangoReporte(Periodo Periodo, DateOnly Inicio, DateOnly Fin, DateTime InicioUtc, DateTime FinUtc, string Titulo)
{
    /// <summary>Fecha de referencia del periodo anterior / siguiente (para navegar).</summary>
    public DateOnly Anterior => Periodo switch { Periodo.Dia => Inicio.AddDays(-1), Periodo.Semana => Inicio.AddDays(-7), _ => Inicio.AddMonths(-1) };
    public DateOnly Siguiente => Fin;
}

public record FilaMetodo(MetodoPago Metodo, int Cantidad, decimal Total);
public record FilaProducto(string Nombre, string Sku, int Unidades, decimal Total);
public record FilaDia(DateOnly Fecha, int Pedidos, decimal Ingresos);
public record FilaPagoReporte(DateTime FechaLocal, string Pedido, string Cliente, MetodoPago Metodo, string? Proveedor, decimal Monto, string? Referencia);

public record ReporteVentas(
    RangoReporte Rango,
    decimal Ingresos, decimal IngresosAnterior, int PagosConfirmados, IReadOnlyList<FilaMetodo> PorMetodo,
    int Pedidos, decimal Vendido, decimal TicketPromedio, decimal Descuentos, decimal Envios,
    int Cancelados, decimal MontoCancelado, int PorCobrar, decimal MontoPorCobrar,
    IReadOnlyList<FilaProducto> TopProductos, IReadOnlyList<FilaDia> PorDia, IReadOnlyList<FilaPagoReporte> Pagos)
{
    /// <summary>Variación de ingresos contra el periodo anterior (null si el anterior fue 0).</summary>
    public decimal? Variacion => IngresosAnterior == 0 ? null : Math.Round((Ingresos - IngresosAnterior) / IngresosAnterior * 100, 1);
}

/// <summary>
/// Cierre de caja para el administrador. Criterio contable:
/// - Ingresos = pagos CONFIRMADOS cuya confirmación cae en el periodo (lo que realmente entró).
/// - Pedidos/vendido = pedidos realizados en el periodo, sin contar cancelados.
/// Los días se cortan a la medianoche de Bolivia (Tienda:ZonaHoraria).
/// </summary>
public class ServicioReportes
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-BO");
    private readonly AppDbContext _db;
    private readonly TimeZoneInfo _zona;
    private readonly TimeProvider _reloj;

    public ServicioReportes(AppDbContext db, IConfiguration config, TimeProvider reloj)
    {
        _db = db;
        _reloj = reloj;
        _zona = ZonaTienda(config["Tienda:ZonaHoraria"]);
    }

    public static TimeZoneInfo ZonaTienda(string? id)
    {
        foreach (var candidato in new[] { id, "America/La_Paz", "SA Western Standard Time" })
        {
            if (string.IsNullOrWhiteSpace(candidato)) continue;
            if (TimeZoneInfo.TryFindSystemTimeZoneById(candidato, out var tz)) return tz;
        }
        return TimeZoneInfo.CreateCustomTimeZone("Bolivia", TimeSpan.FromHours(-4), "Bolivia", "BOT");
    }

    public DateOnly HoyLocal => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(_reloj.GetUtcNow().UtcDateTime, _zona));
    public DateTime ALocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zona);

    public RangoReporte Rango(Periodo periodo, DateOnly referencia)
    {
        var (inicio, fin, titulo) = periodo switch
        {
            Periodo.Dia => (referencia, referencia.AddDays(1), referencia.ToString("dddd d 'de' MMMM 'de' yyyy", Cultura)),
            Periodo.Semana => Semana(referencia),
            _ => (new DateOnly(referencia.Year, referencia.Month, 1), new DateOnly(referencia.Year, referencia.Month, 1).AddMonths(1),
                  referencia.ToString("MMMM 'de' yyyy", Cultura))
        };
        return new RangoReporte(periodo, inicio, fin, AUtc(inicio), AUtc(fin), Capitalizar(titulo));

        static (DateOnly, DateOnly, string) Semana(DateOnly d)
        {
            var lunes = d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
            var domingo = lunes.AddDays(6);
            return (lunes, lunes.AddDays(7), $"semana del {lunes.ToString("d 'de' MMM", Cultura)} al {domingo.ToString("d 'de' MMM 'de' yyyy", Cultura)}");
        }
    }

    private DateTime AUtc(DateOnly fecha) => TimeZoneInfo.ConvertTimeToUtc(fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), _zona);

    public async Task<ReporteVentas> GenerarAsync(Periodo periodo, DateOnly referencia, CancellationToken ct = default)
    {
        var r = Rango(periodo, referencia);
        var anterior = Rango(periodo, r.Anterior);

        var pagos = await _db.Pagos.AsNoTracking()
            .Where(p => p.Estado == EstadoPago.Confirmado && p.FechaConfirmacion >= r.InicioUtc && p.FechaConfirmacion < r.FinUtc)
            .OrderBy(p => p.FechaConfirmacion)
            .Select(p => new
            {
                p.FechaConfirmacion, p.Pedido.Numero, Cliente = p.Pedido.Usuario.Nombre + " " + p.Pedido.Usuario.Apellido,
                p.Metodo, p.Proveedor, p.Monto, p.Referencia
            })
            .ToListAsync(ct);

        var ingresosAnterior = await _db.Pagos
            .Where(p => p.Estado == EstadoPago.Confirmado && p.FechaConfirmacion >= anterior.InicioUtc && p.FechaConfirmacion < anterior.FinUtc)
            .SumAsync(p => (decimal?)p.Monto, ct) ?? 0;

        var pedidos = await _db.Pedidos.AsNoTracking()
            .Where(p => p.Fecha >= r.InicioUtc && p.Fecha < r.FinUtc)
            .Select(p => new
            {
                p.Fecha, p.Estado, p.Total, p.Descuento, p.CostoEnvio,
                Pagado = p.Pagos.Any(x => x.Estado == EstadoPago.Confirmado)
            })
            .ToListAsync(ct);
        var validos = pedidos.Where(p => p.Estado != EstadoPedido.Cancelado).ToList();
        var cancelados = pedidos.Where(p => p.Estado == EstadoPedido.Cancelado).ToList();
        var porCobrar = validos.Where(p => !p.Pagado).ToList();

        var top = (await _db.DetallesPedido.AsNoTracking()
                .Where(d => d.Pedido.Fecha >= r.InicioUtc && d.Pedido.Fecha < r.FinUtc && d.Pedido.Estado != EstadoPedido.Cancelado)
                .GroupBy(d => new { d.ProductoId, d.NombreProducto, d.Sku })
                .Select(g => new { g.Key.NombreProducto, g.Key.Sku, Unidades = g.Sum(d => d.Cantidad), Total = g.Sum(d => d.Subtotal) })
                .OrderByDescending(f => f.Unidades).ThenByDescending(f => f.Total)
                .Take(10)
                .ToListAsync(ct))
            .Select(f => new FilaProducto(f.NombreProducto, f.Sku, f.Unidades, f.Total))
            .ToList();

        var porMetodo = pagos.GroupBy(p => p.Metodo)
            .Select(g => new FilaMetodo(g.Key, g.Count(), g.Sum(p => p.Monto)))
            .OrderByDescending(f => f.Total).ToList();

        var porDia = new List<FilaDia>();
        if (periodo != Periodo.Dia)
        {
            for (var d = r.Inicio; d < r.Fin; d = d.AddDays(1))
            {
                var dia = d;
                porDia.Add(new FilaDia(dia,
                    validos.Count(p => DateOnly.FromDateTime(ALocal(p.Fecha)) == dia),
                    pagos.Where(p => DateOnly.FromDateTime(ALocal(p.FechaConfirmacion!.Value)) == dia).Sum(p => p.Monto)));
            }
        }

        var vendido = validos.Sum(p => p.Total);
        return new ReporteVentas(r,
            pagos.Sum(p => p.Monto), ingresosAnterior, pagos.Count, porMetodo,
            validos.Count, vendido, validos.Count == 0 ? 0 : Math.Round(vendido / validos.Count, 2),
            validos.Sum(p => p.Descuento), validos.Sum(p => p.CostoEnvio),
            cancelados.Count, cancelados.Sum(p => p.Total), porCobrar.Count, porCobrar.Sum(p => p.Total),
            top, porDia,
            pagos.Select(p => new FilaPagoReporte(ALocal(p.FechaConfirmacion!.Value), p.Numero, p.Cliente, p.Metodo, p.Proveedor, p.Monto, p.Referencia)).ToList());
    }

    /// <summary>
    /// CSV para Excel en español: separador ";", coma decimal y BOM UTF-8 (para que los acentos se vean bien).
    /// Las celdas que empiezan con = + - @ se neutralizan para evitar inyección de fórmulas.
    /// </summary>
    public static byte[] ACsv(ReporteVentas rep, string moneda)
    {
        var sb = new StringBuilder();
        void Fila(params object?[] celdas) => sb.AppendLine(string.Join(';', celdas.Select(Celda)));

        Fila("Reporte de ventas", rep.Rango.Titulo);
        Fila("Desde", rep.Rango.Inicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), "Hasta", rep.Rango.Fin.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
        Fila();
        Fila("RESUMEN", $"Monto ({moneda})");
        Fila("Ingresos cobrados", rep.Ingresos);
        Fila("Ingresos periodo anterior", rep.IngresosAnterior);
        Fila("Pagos confirmados", rep.PagosConfirmados);
        Fila("Pedidos realizados", rep.Pedidos);
        Fila("Total vendido", rep.Vendido);
        Fila("Ticket promedio", rep.TicketPromedio);
        Fila("Descuentos otorgados", rep.Descuentos);
        Fila("Envíos cobrados", rep.Envios);
        Fila("Pedidos por cobrar", rep.PorCobrar, rep.MontoPorCobrar);
        Fila("Pedidos cancelados", rep.Cancelados, rep.MontoCancelado);
        Fila();
        Fila("POR MÉTODO DE PAGO", "Pagos", $"Total ({moneda})");
        foreach (var m in rep.PorMetodo) Fila(TextosPedido.Metodo(m.Metodo), m.Cantidad, m.Total);
        Fila();
        Fila("PRODUCTOS MÁS VENDIDOS", "SKU", "Unidades", $"Total ({moneda})");
        foreach (var p in rep.TopProductos) Fila(p.Nombre, p.Sku, p.Unidades, p.Total);
        if (rep.PorDia.Count > 0)
        {
            Fila();
            Fila("POR DÍA", "Pedidos", $"Ingresos ({moneda})");
            foreach (var d in rep.PorDia) Fila(d.Fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), d.Pedidos, d.Ingresos);
        }
        Fila();
        Fila("DETALLE DE PAGOS COBRADOS", "Pedido", "Cliente", "Método", "Pasarela", $"Monto ({moneda})", "Referencia");
        foreach (var p in rep.Pagos)
            Fila(p.FechaLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), p.Pedido, p.Cliente, TextosPedido.Metodo(p.Metodo), p.Proveedor ?? "-", p.Monto, p.Referencia ?? "");

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static string Celda(object? valor)
    {
        var texto = valor switch
        {
            null => "",
            decimal d => d.ToString("0.00", Cultura),
            IFormattable f => f.ToString(null, Cultura),
            _ => valor.ToString() ?? ""
        };
        if (texto.Length > 0 && "=+-@\t\r".Contains(texto[0]) && valor is not decimal and not int) texto = "'" + texto;
        return texto.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + texto.Replace("\"", "\"\"") + "\"" : texto;
    }

    private static string Capitalizar(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Cultura) + s[1..];
}
