namespace GymSaaS.Domain.Common;

/// <summary>
/// Reglas de validacion y URL publica para el logo personalizado de un gimnasio.
/// <para>
/// Tope de 512 KB (suficiente para un logo nitido en WebP/PNG/JPG de hasta 512 px) y sin SVG a
/// proposito, porque un SVG puede incluir scripts y abrir un vector XSS al servirse desde el origen
/// de la API. Reutiliza la deteccion por magic bytes de <see cref="ExerciseMediaRules"/>.
/// </para>
/// </summary>
public static class GymLogoRules
{
    public const int MaxBytes = 512 * 1024;
    public const long MaxRequestBytes = 1024 * 1024;

    public static readonly IReadOnlyList<string> AllowedContentTypes =
        new[] { "image/jpeg", "image/png", "image/webp" };

    public static string? Validate(string? declaredContentType, byte[] bytes)
    {
        const string formats = "JPG, PNG, WebP";

        if (bytes.Length == 0)
        {
            return "El logo llego vacio.";
        }

        if (bytes.Length > MaxBytes)
        {
            return $"El logo no puede superar {MaxBytes / 1024} KB. Formatos: {formats}.";
        }

        var declared = ExerciseMediaRules.NormalizeContentType(declaredContentType);
        if (declared is null || !AllowedContentTypes.Contains(declared))
        {
            return $"El logo debe ser {formats}.";
        }

        var actual = ExerciseMediaRules.SniffContentType(bytes);
        if (actual is null || !AllowedContentTypes.Contains(actual))
        {
            return $"El logo no parece un archivo {formats}: el contenido no coincide con el formato declarado.";
        }

        if (actual != declared)
        {
            return $"El logo dice ser {declared} pero su contenido es {actual}.";
        }

        return null;
    }

    /// <summary>
    /// URL publica del logo con el hash en la consulta para permitir cache inmutable de larga
    /// duracion sin servir nunca un logo viejo cuando el gimnasio lo reemplaza.
    /// </summary>
    public static string? PublicUrl(string? gymCode, string? contentHash)
    {
        if (string.IsNullOrWhiteSpace(gymCode) || string.IsNullOrWhiteSpace(contentHash))
        {
            return null;
        }

        return $"/api/gym-codes/{Uri.EscapeDataString(gymCode)}/logo?v={contentHash}";
    }
}
