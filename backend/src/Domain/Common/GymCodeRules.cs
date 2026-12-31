using System.Security.Cryptography;

namespace GymSaaS.Domain.Common;

/// <summary>
/// La regla del codigo de gimnasio, en un solo lugar: exactamente 4 digitos.
/// Lo usan el registro del gimnasio (genera), la validacion publica y el login (normalizan).
/// </summary>
public static class GymCodeRules
{
    public const int Length = 4;

    /// <summary>
    /// Devuelve el codigo listo para comparar contra la base, o null si no tiene la forma valida.
    /// Se compara como texto para conservar los ceros a la izquierda.
    /// </summary>
    public static string? Normalize(string? raw)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.Length != Length)
        {
            return null;
        }

        foreach (var c in trimmed)
        {
            // Solo digitos ASCII: char.IsDigit acepta los digitos de otros alfabetos (arabe,
            // devanagari), que se verian identicos en la base pero no son el mismo texto.
            if (c is < '0' or > '9')
            {
                return null;
            }
        }

        return trimmed;
    }

    /// <summary>
    /// Un codigo al azar dentro del rango completo. Al azar y no consecutivo a proposito: un
    /// consecutivo diria cuantos gimnasios hay en la plataforma y haria trivial recorrerlos todos.
    /// </summary>
    public static string Random() =>
        RandomNumberGenerator.GetInt32(0, 10_000).ToString($"D{Length}");
}
