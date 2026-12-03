namespace LlamitasStore.Models.Entities;

/// <summary>Carrito persistente: de un usuario registrado o de un visitante identificado por cookie.</summary>
public class Carrito
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    /// <summary>GUID de la cookie del visitante anónimo.</summary>
    public string? TokenAnonimo { get; set; }
    /// <summary>Cupón aplicado (se vuelve a validar al mostrar el carrito y al confirmar el pedido).</summary>
    public string? CodigoCupon { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

    public ICollection<CarritoItem> Items { get; set; } = new List<CarritoItem>();
}

public class CarritoItem
{
    public int Id { get; set; }
    public int CarritoId { get; set; }
    public Carrito Carrito { get; set; } = null!;
    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
    public int Cantidad { get; set; }
    public DateTime FechaAgregado { get; set; } = DateTime.UtcNow;
}

public class Pedido
{
    public int Id { get; set; }
    /// <summary>Número visible para el cliente, p. ej. LS-20261126-00042.</summary>
    public string Numero { get; set; } = string.Empty;
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public EstadoPedido Estado { get; set; } = EstadoPedido.Pendiente;

    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal CostoEnvio { get; set; }
    public decimal Total { get; set; }

    public int? CuponId { get; set; }
    public Cupon? Cupon { get; set; }
    public string? CodigoCupon { get; set; }

    public MetodoPago MetodoPago { get; set; }
    public string? Notas { get; set; }

    // Copia de la dirección al momento de comprar: editar la libreta no altera pedidos pasados.
    public string EnvioDestinatario { get; set; } = string.Empty;
    public string EnvioTelefono { get; set; } = string.Empty;
    public string EnvioDepartamento { get; set; } = string.Empty;
    public string EnvioCiudad { get; set; } = string.Empty;
    public string EnvioDireccion { get; set; } = string.Empty;
    public string? EnvioReferencia { get; set; }

    public DateTime? FechaActualizacion { get; set; }

    public ICollection<DetallePedido> Detalles { get; set; } = new List<DetallePedido>();
    public ICollection<PedidoEstadoHistorial> Historial { get; set; } = new List<PedidoEstadoHistorial>();
    public ICollection<Pago> Pagos { get; set; } = new List<Pago>();
}

public class DetallePedido
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public Pedido Pedido { get; set; } = null!;
    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
    // Copia del producto al momento de comprar.
    public string NombreProducto { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal PrecioUnitario { get; set; }
    public int Cantidad { get; set; }
    public decimal Subtotal { get; set; }
}

public class PedidoEstadoHistorial
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public Pedido Pedido { get; set; } = null!;
    public EstadoPedido Estado { get; set; }
    public string? Comentario { get; set; }
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Intento de pago de un pedido (un pedido puede tener varios: p. ej. una tarjeta rechazada y luego otra aprobada).
/// NUNCA se guardan números de tarjeta, CVV ni claves: la tarjeta se escribe en la pasarela, no en la tienda.
/// Lo poco sensible que devuelve la pasarela (marca y últimos 4 dígitos, datos del pagador) va cifrado en <see cref="DatosCifrados"/>.
/// </summary>
public class Pago
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public Pedido Pedido { get; set; } = null!;
    public MetodoPago Metodo { get; set; }
    public EstadoPago Estado { get; set; } = EstadoPago.Pendiente;
    /// <summary>Monto en la moneda de la tienda (Bs.).</summary>
    public decimal Monto { get; set; }
    /// <summary>Referencia que escribe el cliente (n.º de comprobante de transferencia o QR).</summary>
    public string? Referencia { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public DateTime? FechaConfirmacion { get; set; }
    public int? ConfirmadoPorId { get; set; }
    public Usuario? ConfirmadoPor { get; set; }

    // ---- Pagos en línea (pasarela) ----
    /// <summary>Pasarela que procesa el pago ("prueba-tarjeta", "binancepay"…); null en pagos manuales.</summary>
    public string? Proveedor { get; set; }
    /// <summary>Id de la sesión/orden en la pasarela (para cruzar el webhook con este pago).</summary>
    public string? IdExterno { get; set; }
    /// <summary>Monto cobrado por la pasarela en su moneda (p. ej. USDT en cripto).</summary>
    public decimal? MontoExterno { get; set; }
    public string? MonedaExterna { get; set; }
    /// <summary>Hasta cuándo se espera el pago; después el pedido se cancela y el stock se libera.</summary>
    public DateTime? FechaExpiracion { get; set; }
    /// <summary>Detalles de la pasarela cifrados con ASP.NET Data Protection (JSON).</summary>
    public string? DatosCifrados { get; set; }
    public string? MotivoRechazo { get; set; }

    public ComprobantePago? Comprobante { get; set; }
}

/// <summary>Comprobante (imagen o PDF) que sube el cliente. El contenido se guarda cifrado; solo el personal lo puede ver.</summary>
public class ComprobantePago
{
    public int Id { get; set; }
    public int PagoId { get; set; }
    public Pago Pago { get; set; } = null!;
    public string TipoContenido { get; set; } = string.Empty;
    public int Tamano { get; set; }
    public byte[] ContenidoCifrado { get; set; } = [];
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Cada notificación (webhook) recibida de una pasarela. Sirve para no procesar dos veces el mismo evento
/// y como auditoría; el cuerpo original se guarda cifrado.
/// </summary>
public class EventoPago
{
    public int Id { get; set; }
    public string Proveedor { get; set; } = string.Empty;
    public string IdEvento { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public int? PagoId { get; set; }
    public Pago? Pago { get; set; }
    public string CuerpoCifrado { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

/// <summary>Archivo pequeño de configuración de la tienda (p. ej. la imagen del QR de cobro).</summary>
public class ArchivoTienda
{
    public string Clave { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public byte[] Contenido { get; set; } = [];
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

public class Cupon
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public TipoDescuento Tipo { get; set; }
    public decimal Valor { get; set; }
    public decimal MontoMinimo { get; set; }
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
    public int? UsosMaximos { get; set; }
    public int? UsosPorUsuario { get; set; }
    public int UsosActuales { get; set; }
    public bool Activo { get; set; } = true;
}

/// <summary>Descuento porcentual temporal sobre un producto, una marca o una categoría.</summary>
public class Promocion
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public decimal Porcentaje { get; set; }
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
    public bool Activa { get; set; } = true;
    public int? CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public int? MarcaId { get; set; }
    public Marca? Marca { get; set; }
    public int? ProductoId { get; set; }
    public Producto? Producto { get; set; }
}
