using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Common;

/// <summary>
/// Las reglas de 9.1 para los archivos de un ejercicio: imagen JPG/PNG/WebP hasta 2 MB, animacion
/// GIF/MP4/WebM hasta 3 MB y 15 segundos.
/// <para>
/// 🔴 <b>La duracion no se valida aqui.</b> Leer los 15 segundos exige interpretar el contenedor
/// (atomos MP4, elementos EBML de WebM, los retardos de cada cuadro de un GIF), es decir un parser
/// de video o ffprobe dentro del contenedor. El frontend la mide con un elemento &lt;video&gt; antes
/// de subir y rechaza el archivo, pero <b>eso es una ayuda, no un control</b>: quien llame a la API
/// directamente sube una animacion de tres minutos siempre que pese menos de 3 MB. El tamano si es
/// un control real, y es el que protege la base de datos.
/// </para>
/// </summary>
public static class ExerciseMediaRules
{
    public const int ImageMaxBytes = 2 * 1024 * 1024;
    public const int AnimationMaxBytes = 3 * 1024 * 1024;

    /// <summary>Los 15 segundos de 9.1, aqui solo para que el frontend y el mensaje de error digan lo mismo.</summary>
    public const int AnimationMaxSeconds = 15;

    public static readonly IReadOnlyList<string> ImageContentTypes = new[] { "image/jpeg", "image/png", "image/webp" };

    public static readonly IReadOnlyList<string> AnimationContentTypes = new[] { "image/gif", "video/mp4", "video/webm" };

    public static int MaxBytes(ExerciseMediaKind kind) =>
        kind == ExerciseMediaKind.Image ? ImageMaxBytes : AnimationMaxBytes;

    public static IReadOnlyList<string> ContentTypes(ExerciseMediaKind kind) =>
        kind == ExerciseMediaKind.Image ? ImageContentTypes : AnimationContentTypes;

    /// <summary>
    /// Valida un archivo ya leido en memoria. Devuelve null si esta bien, o el mensaje en espanol
    /// que se le muestra al entrenador.
    /// </summary>
    public static string? Validate(ExerciseMediaKind kind, string? declaredContentType, byte[] bytes)
    {
        var limit = MaxBytes(kind);
        var label = kind == ExerciseMediaKind.Image ? "La imagen" : "La animacion";
        var formats = kind == ExerciseMediaKind.Image ? "JPG, PNG, WebP" : "GIF, MP4, WebM";

        if (bytes.Length == 0)
        {
            return $"{label} llego vacia.";
        }

        if (bytes.Length > limit)
        {
            return $"{label} no puede superar {limit / (1024 * 1024)} MB. Formatos: {formats}";
        }

        var declared = NormalizeContentType(declaredContentType);
        if (declared is null || !ContentTypes(kind).Contains(declared))
        {
            return $"{label} debe ser {formats}.";
        }

        // El tipo declarado lo elige quien sube el archivo, asi que por si solo no dice nada: un .exe
        // renombrado a .png llega como image/png. Los primeros bytes si son del archivo de verdad, y
        // es lo que evita guardar en la base algo que el navegador acabara intentando interpretar.
        var actual = SniffContentType(bytes);
        if (actual is null || !ContentTypes(kind).Contains(actual))
        {
            return $"{label} no parece un archivo {formats}: el contenido no coincide con el formato declarado.";
        }

        if (actual != declared)
        {
            return $"{label} dice ser {declared} pero su contenido es {actual}.";
        }

        return null;
    }

    public static string? NormalizeContentType(string? contentType)
    {
        var value = (contentType ?? string.Empty).Trim().ToLowerInvariant();
        // Un navegador puede enviar "image/jpeg; charset=..." o el alias antiguo de JPEG.
        var separator = value.IndexOf(';');
        if (separator >= 0)
        {
            value = value[..separator].Trim();
        }

        return value switch
        {
            "" => null,
            "image/jpg" => "image/jpeg",
            _ => value
        };
    }

    /// <summary>El tipo real segun los primeros bytes, o null si no reconoce ninguno de los seis.</summary>
    public static string? SniffContentType(byte[] bytes)
    {
        if (StartsWith(bytes, 0xFF, 0xD8, 0xFF))
        {
            return "image/jpeg";
        }

        if (StartsWith(bytes, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A))
        {
            return "image/png";
        }

        // GIF87a / GIF89a.
        if (StartsWith(bytes, 0x47, 0x49, 0x46, 0x38))
        {
            return "image/gif";
        }

        // WebP y MP4 no se reconocen por el arranque: los dos son contenedores con el marcador
        // desplazado (RIFF....WEBP y ....ftyp).
        if (bytes.Length >= 12 && StartsWith(bytes, 0x52, 0x49, 0x46, 0x46) && Matches(bytes, 8, 0x57, 0x45, 0x42, 0x50))
        {
            return "image/webp";
        }

        if (bytes.Length >= 12 && Matches(bytes, 4, 0x66, 0x74, 0x79, 0x70))
        {
            return "video/mp4";
        }

        // EBML, el contenedor de Matroska y por tanto de WebM.
        if (StartsWith(bytes, 0x1A, 0x45, 0xDF, 0xA3))
        {
            return "video/webm";
        }

        return null;
    }

    private static bool StartsWith(byte[] bytes, params byte[] signature) => Matches(bytes, 0, signature);

    private static bool Matches(byte[] bytes, int offset, params byte[] signature)
    {
        if (bytes.Length < offset + signature.Length)
        {
            return false;
        }

        for (var i = 0; i < signature.Length; i++)
        {
            if (bytes[offset + i] != signature[i])
            {
                return false;
            }
        }

        return true;
    }
}
