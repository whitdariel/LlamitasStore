using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace LlamitasStore.Services.Pagos;

/// <summary>
/// Cifrado de la información de pagos con ASP.NET Data Protection (AES-256-CBC + HMACSHA256, claves rotadas cada 90 días).
/// Las claves viven FUERA de la base de datos (carpeta Seguridad:CarpetaClaves), así que quien obtenga
/// una copia de la base de Supabase no puede leer comprobantes ni detalles de pago.
/// </summary>
public class CifradorPagos
{
    private readonly IDataProtector _datos;
    private readonly IDataProtector _archivos;

    public CifradorPagos(IDataProtectionProvider proveedor)
    {
        _datos = proveedor.CreateProtector("LlamitasStore.Pagos.Datos.v1");
        _archivos = proveedor.CreateProtector("LlamitasStore.Pagos.Comprobantes.v1");
    }

    public string Cifrar(string texto) => _datos.Protect(texto);
    public string Descifrar(string cifrado) => _datos.Unprotect(cifrado);

    public string CifrarJson<T>(T valor) => Cifrar(JsonSerializer.Serialize(valor));

    public Dictionary<string, string>? DescifrarDiccionario(string? cifrado)
    {
        if (string.IsNullOrEmpty(cifrado)) return null;
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(Descifrar(cifrado)); }
        catch (System.Security.Cryptography.CryptographicException) { return null; } // clave perdida o dato alterado
    }

    public byte[] CifrarArchivo(byte[] contenido) => _archivos.Protect(contenido);
    public byte[] DescifrarArchivo(byte[] cifrado) => _archivos.Unprotect(cifrado);
}
