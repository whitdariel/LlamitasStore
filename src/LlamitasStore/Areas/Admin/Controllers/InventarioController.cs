using System.ComponentModel.DataAnnotations;
using System.Globalization;
using LlamitasStore.Data;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services.Catalogo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LlamitasStore.Areas.Admin.Controllers;

/// <summary>
/// Inventario: stock, precios y estado de los productos.
/// Vendedor: ajusta stock (entradas y correcciones). Administrador: además edita precios y estado.
/// Cada cambio de stock queda en movimiento_inventario y cada cambio de precio en historial_precio.
/// </summary>
[Area("Admin")]
[Route("admin/inventario")]
[Authorize(Roles = Roles.Personal)]
public class InventarioController : Controller
{
    public const int TamanoPagina = 25;
    private readonly AppDbContext _db;
    private readonly UserManager<Usuario> _usuarios;
    private readonly ILogger<InventarioController> _logger;

    public InventarioController(AppDbContext db, UserManager<Usuario> usuarios, ILogger<InventarioController> logger)
    {
        _db = db;
        _usuarios = usuarios;
        _logger = logger;
    }

    private int UsuarioId => int.Parse(_usuarios.GetUserId(User)!);

    public record FilaInventario(int Id, string Sku, string Nombre, string Categoria, string Marca, decimal Precio, decimal? PrecioOferta,
        int Stock, int StockMinimo, EstadoProducto Estado, string? Imagen);

    public record ListaInventarioVm(IReadOnlyList<FilaInventario> Filas, string? Q, string Filtro, int Pagina, int TotalPaginas, int Total,
        int Agotados, int StockBajo);

    public class ProductoEdicionVm
    {
        [Required(ErrorMessage = "Escribe el nombre."), StringLength(150)] public string Nombre { get; set; } = "";
        [Required(ErrorMessage = "Escribe el precio."), StringLength(20)] public string Precio { get; set; } = "";
        [StringLength(20)] public string? PrecioOferta { get; set; }
        [StringLength(20)] public string? PrecioCosto { get; set; }
        [Range(0, 100000, ErrorMessage = "Stock mínimo inválido.")] public int StockMinimo { get; set; }
        public EstadoProducto Estado { get; set; }
        public bool Destacado { get; set; }
        public bool EsNuevo { get; set; }
    }

    public record DetalleVm(Producto Producto, ProductoEdicionVm Edicion, IReadOnlyList<MovimientoInventario> Movimientos,
        IReadOnlyList<HistorialPrecio> Precios);

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? filtro, int pagina = 1, CancellationToken ct = default)
    {
        filtro = filtro is "bajo" or "agotado" or "inactivos" ? filtro : "todos";
        var consulta = _db.Productos.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            var patron = "%" + ServicioCatalogo.EscaparLike(q) + "%";
            consulta = consulta.Where(p => EF.Functions.ILike(p.Nombre, patron, "\\") || EF.Functions.ILike(p.Sku, patron, "\\")
                                           || EF.Functions.ILike(p.Marca.Nombre, patron, "\\"));
        }
        consulta = filtro switch
        {
            "bajo" => consulta.Where(p => p.Estado == EstadoProducto.Activo && p.Stock > 0 && p.Stock <= p.StockMinimo),
            "agotado" => consulta.Where(p => p.Estado == EstadoProducto.Activo && p.Stock == 0),
            "inactivos" => consulta.Where(p => p.Estado != EstadoProducto.Activo),
            _ => consulta
        };

        var total = await consulta.CountAsync(ct);
        var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPagina));
        pagina = Math.Clamp(pagina, 1, totalPaginas);
        var filas = await consulta
            .OrderBy(p => p.Stock == 0 ? 0 : p.Stock <= p.StockMinimo ? 1 : 2).ThenBy(p => p.Nombre)
            .Skip((pagina - 1) * TamanoPagina).Take(TamanoPagina)
            .Select(p => new FilaInventario(p.Id, p.Sku, p.Nombre, p.Categoria.Nombre, p.Marca.Nombre, p.Precio, p.PrecioOferta,
                p.Stock, p.StockMinimo, p.Estado,
                p.Imagenes.OrderByDescending(i => i.EsPrincipal).ThenBy(i => i.Orden).Select(i => i.Url).FirstOrDefault()))
            .ToListAsync(ct);

        var agotados = await _db.Productos.CountAsync(p => p.Estado == EstadoProducto.Activo && p.Stock == 0, ct);
        var bajo = await _db.Productos.CountAsync(p => p.Estado == EstadoProducto.Activo && p.Stock > 0 && p.Stock <= p.StockMinimo, ct);
        return View(new ListaInventarioVm(filas, q, filtro, pagina, totalPaginas, total, agotados, bajo));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Producto(int id, CancellationToken ct)
    {
        var vm = await ArmarAsync(id, null, ct);
        return vm is null ? NotFound() : View(vm);
    }

    /// <summary>Entrada de mercadería (suma) o corrección por conteo/merma (fija el stock contado).</summary>
    [HttpPost("{id:int}/stock")]
    public async Task<IActionResult> AjustarStock(int id, string tipo, int cantidad, string? motivo, CancellationToken ct)
    {
        motivo = motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length > 250)
            return Error(id, "Escribe el motivo del movimiento (máx. 250 caracteres).");

        var esEntrada = tipo == "entrada";
        if (esEntrada && cantidad is < 1 or > 100000) return Error(id, "La entrada debe ser de 1 a 100000 unidades.");
        if (!esEntrada && cantidad is < 0 or > 100000) return Error(id, "El stock contado debe estar entre 0 y 100000.");

        var resultado = await _db.EnTransaccionAsync(async c =>
        {
            var p = await _db.Productos.FirstOrDefaultAsync(x => x.Id == id, c);
            if (p is null) return (int?)null;
            var anterior = p.Stock;
            p.Stock = esEntrada ? p.Stock + cantidad : cantidad;
            p.FechaActualizacion = DateTime.UtcNow;
            var delta = p.Stock - anterior;
            if (delta == 0) return 0;
            _db.MovimientosInventario.Add(new MovimientoInventario
            {
                ProductoId = id, Tipo = esEntrada ? TipoMovimiento.Entrada : TipoMovimiento.Ajuste, Cantidad = delta,
                StockResultante = p.Stock, Motivo = motivo, UsuarioId = UsuarioId, Fecha = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(c);
            return delta;
        }, ct);

        if (resultado is null) return NotFound();
        _logger.LogInformation("Stock del producto {Producto} ajustado en {Delta} por {Usuario}", id, resultado, UsuarioId);
        TempData["Exito"] = resultado == 0 ? "El stock ya tenía ese valor: no se registró ningún movimiento." : $"Stock actualizado ({(resultado > 0 ? "+" : "")}{resultado}).";
        return RedirectToAction(nameof(Producto), new { id });
    }

    [HttpPost("{id:int}")]
    [Authorize(Roles = Roles.Administrador)]
    public async Task<IActionResult> Producto(int id, ProductoEdicionVm vm, CancellationToken ct)
    {
        var precio = LeerDecimal(vm.Precio, nameof(vm.Precio), obligatorio: true);
        var oferta = LeerDecimal(vm.PrecioOferta, nameof(vm.PrecioOferta), obligatorio: false);
        var costo = LeerDecimal(vm.PrecioCosto, nameof(vm.PrecioCosto), obligatorio: false) ?? 0;
        if (precio is <= 0) ModelState.AddModelError(nameof(vm.Precio), "El precio debe ser mayor que 0.");
        if (oferta is not null && precio is not null && (oferta <= 0 || oferta >= precio))
            ModelState.AddModelError(nameof(vm.PrecioOferta), "La oferta debe ser mayor que 0 y menor que el precio (déjala vacía para quitarla).");
        if (!Enum.IsDefined(vm.Estado)) ModelState.AddModelError(nameof(vm.Estado), "Estado inválido.");

        if (!ModelState.IsValid)
        {
            var conErrores = await ArmarAsync(id, vm, ct);
            return conErrores is null ? NotFound() : View(conErrores);
        }

        var p = await _db.Productos.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();

        if (p.Precio != precio || p.PrecioOferta != oferta)
        {
            _db.HistorialPrecios.Add(new HistorialPrecio
            {
                ProductoId = id, PrecioAnterior = p.Precio, PrecioNuevo = precio!.Value,
                PrecioOfertaAnterior = p.PrecioOferta, PrecioOfertaNuevo = oferta, UsuarioId = UsuarioId, Fecha = DateTime.UtcNow
            });
        }
        p.Nombre = vm.Nombre.Trim();
        p.Precio = precio!.Value;
        p.PrecioOferta = oferta;
        p.PrecioCosto = costo;
        p.StockMinimo = vm.StockMinimo;
        p.Estado = vm.Estado;
        p.Destacado = vm.Destacado;
        p.EsNuevo = vm.EsNuevo;
        p.FechaActualizacion = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        TempData["Exito"] = "Producto actualizado.";
        return RedirectToAction(nameof(Producto), new { id });
    }

    // ---------- Alta de productos (solo administrador) ----------

    public class ProductoNuevoVm
    {
        [Required(ErrorMessage = "Escribe el SKU."), StringLength(40), RegularExpression(@"^[A-Za-z0-9\-_.]+$", ErrorMessage = "El SKU solo puede tener letras, números, guiones y puntos.")]
        public string Sku { get; set; } = "";
        [Required(ErrorMessage = "Escribe el nombre."), StringLength(150)] public string Nombre { get; set; } = "";
        [StringLength(80)] public string? Modelo { get; set; }
        [Range(1, int.MaxValue, ErrorMessage = "Elige la categoría.")] public int CategoriaId { get; set; }
        [Range(1, int.MaxValue, ErrorMessage = "Elige la marca.")] public int MarcaId { get; set; }
        [Required(ErrorMessage = "Escribe una descripción corta."), StringLength(300)] public string DescripcionCorta { get; set; } = "";
        [StringLength(4000)] public string? Descripcion { get; set; }
        [Required(ErrorMessage = "Escribe el precio."), StringLength(20)] public string Precio { get; set; } = "";
        [StringLength(20)] public string? PrecioOferta { get; set; }
        [StringLength(20)] public string? PrecioCosto { get; set; }
        [Range(0, 100000, ErrorMessage = "Stock inicial inválido.")] public int Stock { get; set; }
        [Range(0, 100000, ErrorMessage = "Stock mínimo inválido.")] public int StockMinimo { get; set; } = 3;
        [Range(0, 120, ErrorMessage = "Garantía inválida.")] public int GarantiaMeses { get; set; } = 12;
        public EstadoProducto Estado { get; set; } = EstadoProducto.Activo;
        public bool Destacado { get; set; }
        public bool EsNuevo { get; set; } = true;
        public IFormFile? Imagen { get; set; }
    }

    public record NuevoVm(ProductoNuevoVm Datos, IReadOnlyList<Categoria> Categorias, IReadOnlyList<Marca> Marcas);

    [HttpGet("nuevo")]
    [Authorize(Roles = Roles.Administrador)]
    public async Task<IActionResult> Nuevo(CancellationToken ct) => View(await ArmarNuevoAsync(new ProductoNuevoVm(), ct));

    [HttpPost("nuevo")]
    [Authorize(Roles = Roles.Administrador)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Nuevo(ProductoNuevoVm vm, CancellationToken ct)
    {
        vm.Sku = vm.Sku.Trim().ToUpperInvariant();
        var precio = LeerDecimal(vm.Precio, nameof(vm.Precio), obligatorio: true);
        var oferta = LeerDecimal(vm.PrecioOferta, nameof(vm.PrecioOferta), obligatorio: false);
        var costo = LeerDecimal(vm.PrecioCosto, nameof(vm.PrecioCosto), obligatorio: false) ?? 0;
        if (precio is <= 0) ModelState.AddModelError(nameof(vm.Precio), "El precio debe ser mayor que 0.");
        if (oferta is not null && precio is not null && (oferta <= 0 || oferta >= precio))
            ModelState.AddModelError(nameof(vm.PrecioOferta), "La oferta debe ser mayor que 0 y menor que el precio.");
        if (!Enum.IsDefined(vm.Estado)) ModelState.AddModelError(nameof(vm.Estado), "Estado inválido.");
        if (!await _db.Categorias.AnyAsync(c => c.Id == vm.CategoriaId, ct)) ModelState.AddModelError(nameof(vm.CategoriaId), "Elige la categoría.");
        if (!await _db.Marcas.AnyAsync(m => m.Id == vm.MarcaId, ct)) ModelState.AddModelError(nameof(vm.MarcaId), "Elige la marca.");
        if (await _db.Productos.AnyAsync(p => p.Sku == vm.Sku, ct)) ModelState.AddModelError(nameof(vm.Sku), "Ya existe un producto con ese SKU.");

        (byte[]? Contenido, string? Tipo, string? Error) imagen = (null, null, null);
        if (vm.Imagen is { Length: > 0 })
        {
            imagen = await LlamitasStore.Services.Pagos.ValidadorArchivos.LeerAsync(vm.Imagen, 5, soloImagen: true, ct);
            if (imagen.Error is not null) ModelState.AddModelError(nameof(vm.Imagen), imagen.Error);
        }

        if (!ModelState.IsValid) return View(await ArmarNuevoAsync(vm, ct));

        var p = new Producto
        {
            Sku = vm.Sku, Nombre = vm.Nombre.Trim(), Slug = await SlugUnicoAsync(vm.Nombre, ct), Modelo = vm.Modelo?.Trim(),
            CategoriaId = vm.CategoriaId, MarcaId = vm.MarcaId,
            DescripcionCorta = vm.DescripcionCorta.Trim(), Descripcion = vm.Descripcion?.Trim() ?? vm.DescripcionCorta.Trim(),
            Precio = precio!.Value, PrecioOferta = oferta, PrecioCosto = costo,
            Stock = vm.Stock, StockMinimo = vm.StockMinimo, GarantiaMeses = vm.GarantiaMeses,
            Estado = vm.Estado, Destacado = vm.Destacado, EsNuevo = vm.EsNuevo, FechaCreacion = DateTime.UtcNow
        };
        if (imagen.Contenido is not null)
            p.Imagenes.Add(new ProductoImagen { Url = await GuardarImagenAsync(imagen.Contenido, imagen.Tipo!, ct), TextoAlternativo = Corto(p.Nombre, 200), EsPrincipal = true });

        await _db.EnTransaccionAsync(async c =>
        {
            _db.Productos.Add(p);
            await _db.SaveChangesAsync(c);
            if (p.Stock > 0)
            {
                _db.MovimientosInventario.Add(new MovimientoInventario
                {
                    ProductoId = p.Id, Tipo = TipoMovimiento.Entrada, Cantidad = p.Stock, StockResultante = p.Stock,
                    Motivo = "Stock inicial al crear el producto", UsuarioId = UsuarioId, Fecha = DateTime.UtcNow
                });
                await _db.SaveChangesAsync(c);
            }
            return true;
        }, ct);

        _logger.LogInformation("Producto {Producto} ({Sku}) creado por {Usuario}", p.Id, p.Sku, UsuarioId);
        TempData["Exito"] = "Producto creado.";
        return RedirectToAction(nameof(Producto), new { id = p.Id });
    }

    /// <summary>Agrega una imagen a un producto existente (la primera queda como principal).</summary>
    [HttpPost("{id:int}/imagen")]
    [Authorize(Roles = Roles.Administrador)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> SubirImagen(int id, IFormFile? imagen, bool principal, CancellationToken ct)
    {
        var p = await _db.Productos.Include(x => x.Imagenes).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        var (contenido, tipo, error) = await LlamitasStore.Services.Pagos.ValidadorArchivos.LeerAsync(imagen, 5, soloImagen: true, ct);
        if (error is not null) return Error(id, error);

        principal = principal || p.Imagenes.Count == 0;
        if (principal) foreach (var i in p.Imagenes) i.EsPrincipal = false;
        p.Imagenes.Add(new ProductoImagen
        {
            Url = await GuardarImagenAsync(contenido!, tipo!, ct), TextoAlternativo = Corto(p.Nombre, 200),
            EsPrincipal = principal, Orden = p.Imagenes.Count == 0 ? 0 : p.Imagenes.Max(i => i.Orden) + 1
        });
        p.FechaActualizacion = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["Exito"] = "Imagen agregada.";
        return RedirectToAction(nameof(Producto), new { id });
    }

    private async Task<NuevoVm> ArmarNuevoAsync(ProductoNuevoVm datos, CancellationToken ct) => new(datos,
        await _db.Categorias.AsNoTracking().OrderBy(c => c.Orden).ThenBy(c => c.Nombre).ToListAsync(ct),
        await _db.Marcas.AsNoTracking().OrderBy(m => m.Nombre).ToListAsync(ct));

    /// <summary>Guarda en wwwroot/uploads/productos con nombre aleatorio (el nombre original nunca se usa).</summary>
    private async Task<string> GuardarImagenAsync(byte[] contenido, string tipo, CancellationToken ct)
    {
        var ext = tipo switch { "image/png" => ".png", "image/webp" => ".webp", _ => ".jpg" };
        var entorno = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var carpeta = Path.Combine(entorno.WebRootPath, "uploads", "productos");
        Directory.CreateDirectory(carpeta);
        var nombre = Guid.NewGuid().ToString("N") + ext;
        await System.IO.File.WriteAllBytesAsync(Path.Combine(carpeta, nombre), contenido, ct);
        return "/uploads/productos/" + nombre;
    }

    private async Task<string> SlugUnicoAsync(string nombre, CancellationToken ct)
    {
        var normal = nombre.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder();
        foreach (var ch in normal)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsAsciiLetterOrDigit(ch) ? ch : '-');
        }
        var baseSlug = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
        if (baseSlug.Length == 0) baseSlug = "producto";
        baseSlug = Corto(baseSlug, 170).TrimEnd('-');
        var slug = baseSlug;
        for (var n = 2; await _db.Productos.AnyAsync(p => p.Slug == slug, ct); n++) slug = $"{baseSlug}-{n}";
        return slug;
    }

    private static string Corto(string s, int max) => s.Length <= max ? s : s[..max];

    private IActionResult Error(int id, string mensaje)
    {
        TempData["Error"] = mensaje;
        return RedirectToAction(nameof(Producto), new { id });
    }

    /// <summary>Acepta "1590,50" o "1590.50" sin depender del idioma del servidor.</summary>
    private decimal? LeerDecimal(string? texto, string campo, bool obligatorio)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            if (obligatorio) ModelState.AddModelError(campo, "Este campo es obligatorio.");
            return null;
        }
        var limpio = texto.Trim().Replace(" ", "");
        if (limpio.Contains(',') && limpio.Contains('.')) limpio = limpio.Replace(".", ""); // 1.590,50
        limpio = limpio.Replace(',', '.');
        if (decimal.TryParse(limpio, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) && v is >= 0 and < 10_000_000)
            return Math.Round(v, 2);
        ModelState.AddModelError(campo, "Escribe un monto válido (ej.: 1590,50).");
        return null;
    }

    private static string Texto(decimal? v) => v?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";

    private async Task<DetalleVm?> ArmarAsync(int id, ProductoEdicionVm? edicion, CancellationToken ct)
    {
        var p = await _db.Productos.AsNoTracking()
            .Include(x => x.Categoria).Include(x => x.Marca).Include(x => x.Imagenes)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return null;

        edicion ??= new ProductoEdicionVm
        {
            Nombre = p.Nombre, Precio = Texto(p.Precio), PrecioOferta = Texto(p.PrecioOferta), PrecioCosto = Texto(p.PrecioCosto),
            StockMinimo = p.StockMinimo, Estado = p.Estado, Destacado = p.Destacado, EsNuevo = p.EsNuevo
        };
        var movimientos = await _db.MovimientosInventario.AsNoTracking().Include(m => m.Usuario)
            .Where(m => m.ProductoId == id).OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).Take(30).ToListAsync(ct);
        var precios = await _db.HistorialPrecios.AsNoTracking().Include(h => h.Usuario)
            .Where(h => h.ProductoId == id).OrderByDescending(h => h.Fecha).Take(10).ToListAsync(ct);
        return new DetalleVm(p, edicion, movimientos, precios);
    }
}
