using System.Threading.RateLimiting;
using LlamitasStore.Data;
using LlamitasStore.Data.Semilla;
using LlamitasStore.Infraestructura;
using LlamitasStore.Models.Entities;
using LlamitasStore.Services;
using LlamitasStore.Services.Catalogo;
using LlamitasStore.Services.Correo;
using LlamitasStore.Services.Cuentas;
using LlamitasStore.Services.Pagos;
using LlamitasStore.Services.Reportes;
using LlamitasStore.Services.Ventas;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Base de datos (PostgreSQL / Supabase) ----------
var cadena = config.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(cadena))
    throw new InvalidOperationException(
        "Falta ConnectionStrings:DefaultConnection. Configúrala con user-secrets o variables de entorno (no en appsettings: lleva la contraseña).");

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(cadena, pg => pg.EnableRetryOnFailure(3)));

// ---------- Identidad ----------
builder.Services
    .AddIdentity<Usuario, Rol>(OpcionesIdentidad.Configurar)
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager<SignInManagerLlamitas>()
    .AddClaimsPrincipalFactory<UsuarioClaimsFactory>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<ErroresIdentidadEs>();

// Enlaces de recuperación de contraseña: válidos 3 horas (y de un solo uso: al cambiar la clave cambia el SecurityStamp).
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(3));

// Si un admin desactiva a un usuario, se cambia su SecurityStamp y la sesión cae en <= 5 minutos.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

// Producción: cookies solo por HTTPS. Desarrollo: también por http://localhost (el certificado local puede no ser de confianza).
var politicaCookies = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/cuenta/login";
    o.LogoutPath = "/cuenta/logout";
    o.AccessDeniedPath = "/cuenta/acceso-denegado";
    o.Cookie.Name = ".LlamitasStore.Sesion";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = politicaCookies;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
});

var autenticacion = builder.Services.AddAuthentication();
var googleId = config["Authentication:Google:ClientId"];
var googleSecreto = config["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecreto))
{
    autenticacion.AddGoogle(o =>
    {
        o.ClientId = googleId;
        o.ClientSecret = googleSecreto;
        o.ClaimActions.MapJsonKey("email_verified", "email_verified");
        o.ClaimActions.MapJsonKey("picture", "picture");
        o.Events.OnRemoteFailure = ctx =>
        {
            ctx.Response.Redirect("/cuenta/login?error=externo");
            ctx.HandleResponse();
            return Task.CompletedTask;
        };
    });
}

builder.Services.AddAuthorization();

// ---------- MVC, antiforgery y límites ----------
builder.Services.AddControllersWithViews(o =>
{
    // Todo POST/PUT/DELETE exige token CSRF aunque se olvide el atributo.
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add<TokenVencidoFiltro>();
});
builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name = ".LlamitasStore.Csrf";
    o.Cookie.SecurePolicy = politicaCookies;
    o.HeaderName = "X-CSRF-TOKEN";
});
builder.Services.AddRouting(o => o.LowercaseUrls = true);

// Español sin entidades: "contraseña" se escribe tal cual en vez de "contrase&#xF1;a".
// Los caracteres peligrosos para XSS (< > & " ') se siguen codificando siempre.
builder.Services.AddWebEncoders(o => o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

var limiteFormularios = config.GetValue("Limites:FormulariosPorMinuto", 10);
var limiteBusqueda = config.GetValue("Limites:BusquedasPorMinuto", 90);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Login, registro, recuperación y contacto: N envíos por minuto por IP.
    o.AddPolicy(PoliticasLimite.Formularios, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limiteFormularios, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    // Sugerencias del buscador (se piden mientras se escribe).
    o.AddPolicy(PoliticasLimite.Busqueda, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limiteBusqueda, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddScoped<DatosIniciales>();

// ---------- Servicios de la tienda ----------
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AjustesTienda>();
builder.Services.AddScoped<ServicioPrecios>();
builder.Services.AddScoped<ServicioCatalogo>();
builder.Services.AddScoped<ServicioInicio>();

// ---------- Cuentas de usuario ----------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ServicioDirecciones>();
builder.Services.AddScoped<ServicioFavoritos>();
builder.Services.AddScoped<FavoritosDelUsuario>();
builder.Services.AddScoped<ServicioLoginExterno>();
// ---------- Carrito y pedidos ----------
builder.Services.AddScoped<ServicioCupones>();
builder.Services.AddScoped<ServicioCarrito>();
builder.Services.AddScoped<CarritoActual>();
builder.Services.AddScoped<ServicioPedidos>();

// ---------- Pagos ----------
// Claves de cifrado FUERA de la base de datos: una copia de la base no basta para leer comprobantes ni datos de pago.
// En producción la carpeta debe estar en un volumen persistente y con respaldo (si se pierde, lo cifrado no se recupera).
var carpetaClaves = config["Seguridad:CarpetaClaves"] is { Length: > 0 } c ? c : Path.Combine(builder.Environment.ContentRootPath, "App_Data", "claves");
builder.Services.AddDataProtection()
    .SetApplicationName("LlamitasStore")
    .PersistKeysToFileSystem(new DirectoryInfo(carpetaClaves));

builder.Services.Configure<OpcionesPagos>(config.GetSection("Pagos"));
builder.Services.AddSingleton<CifradorPagos>();
builder.Services.AddSingleton<IPasarelaPago, PasarelaPruebaTarjeta>();
builder.Services.AddSingleton<IPasarelaPago, PasarelaPruebaCripto>();
builder.Services.AddHttpClient<PasarelaBinancePay>();
builder.Services.AddTransient<IPasarelaPago>(sp => sp.GetRequiredService<PasarelaBinancePay>());
builder.Services.AddScoped<SelectorPasarelas>();
builder.Services.AddScoped<ServicioPagos>();
builder.Services.AddScoped<ServicioReportes>();
builder.Services.AddHostedService<VencimientoPagos>();

builder.Services.Configure<OpcionesCorreo>(config.GetSection("Correo"));
builder.Services.AddSingleton<PlantillasCorreo>();
if (!string.IsNullOrWhiteSpace(config["Correo:Smtp:Host"]))
    builder.Services.AddSingleton<IEnviadorCorreo, EnviadorSmtp>();
else if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<IEnviadorCorreo, EnviadorArchivo>();
else
    builder.Services.AddSingleton<IEnviadorCorreo, EnviadorNoConfigurado>();

var app = builder.Build();

// ---------- Migraciones y datos iniciales ----------
if (config.GetValue("Database:MigrarAlIniciar", false))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DatosIniciales>().EjecutarAsync();
}

// ---------- Pipeline ----------
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/error/500");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseHttpsRedirection();
app.UseCabecerasSeguridad();
// Imágenes de productos subidas desde el panel (MapStaticAssets solo sirve lo que existía al compilar).
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(
        Directory.CreateDirectory(Path.Combine(app.Environment.WebRootPath, "uploads")).FullName),
    RequestPath = "/uploads",
    ServeUnknownFileTypes = false
});
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UsePersonalAlPanel();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "areas",
        pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

/// <summary>Expuesto para pruebas de integración (WebApplicationFactory).</summary>
public partial class Program;
