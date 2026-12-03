namespace LlamitasStore.Services.Pagos;

/// <summary>
/// Valida archivos subidos por su contenido real (firma de bytes), no por la extensión ni por el
/// Content-Type que manda el navegador, que el usuario puede falsificar.
/// </summary>
public static class ValidadorArchivos
{
    public static async Task<(byte[]? Contenido, string? Tipo, string? Error)> LeerAsync(
        IFormFile? archivo, int maximoMb, bool soloImagen, CancellationToken ct)
    {
        if (archivo is null || archivo.Length == 0) return (null, null, "Elige un archivo.");
        if (archivo.Length > maximoMb * 1024L * 1024L) return (null, null, $"El archivo pesa más de {maximoMb} MB.");

        using var ms = new MemoryStream((int)archivo.Length);
        await archivo.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        var tipo = Detectar(bytes);
        if (tipo is null || (soloImagen && tipo == "application/pdf"))
            return (null, null, soloImagen ? "Sube una imagen JPG, PNG o WEBP." : "Sube una imagen (JPG, PNG, WEBP) o un PDF.");
        return (bytes, tipo, null);
    }

    public static string? Detectar(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        if (b.Length >= 5 && b[..5].SequenceEqual("%PDF-"u8)) return "application/pdf";
        return null;
    }
}
