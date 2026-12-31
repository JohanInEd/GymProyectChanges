namespace GymSaaS.Domain.Common;

/// <summary>
/// Las reglas del registro de maquinas, en un solo lugar: el vocabulario de estados y la forma del
/// codigo interno.
/// <para>
/// Los estados se guardan con las mismas cadenas en espanol que la pestana Operaciones ya enviaba,
/// no como enum: cambiarlas obligaria a migrar las filas existentes y a tocar una pantalla que
/// funciona, sin ganar nada. La correspondencia con la especificacion (4.3) es uno a uno —
/// Operativo = disponible, Mantenimiento = mantenimiento, Fuera de servicio = baja.
/// </para>
/// </summary>
public static class MachineRules
{
    public const string Available = "Operativo";
    public const string Maintenance = "Mantenimiento";
    public const string OutOfService = "Fuera de servicio";

    public const int CodeMaxLength = 40;
    public const int MaxUnits = 999;

    public static readonly IReadOnlyList<string> Statuses = new[] { Available, Maintenance, OutOfService };

    /// <summary>
    /// Una maquina esta usable solo si esta operativa. Es lo que decide si la rutina del socio
    /// muestra la etiqueta "Maquina no disponible" (HU-14).
    /// </summary>
    public static bool IsUsable(string? status) =>
        string.Equals(status, Available, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Devuelve el estado normalizado, o null si no es uno de los tres. Se compara sin distinguir
    /// mayusculas para que "operativo" escrito a mano en un curl no cree un cuarto estado que
    /// ninguna pantalla sabria mostrar.
    /// </summary>
    public static string? NormalizeStatus(string? raw)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        return Statuses.FirstOrDefault(s => string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// El codigo interno tal y como se guarda: sin espacios y en mayusculas. Se normaliza porque el
    /// indice unico compara texto exacto, y "maq-014" escrito en minuscula tiene que chocar con
    /// "MAQ-014" en lugar de crear una segunda ficha de la misma maquina.
    /// </summary>
    public static string? NormalizeCode(string? raw)
    {
        var trimmed = (raw ?? string.Empty).Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
