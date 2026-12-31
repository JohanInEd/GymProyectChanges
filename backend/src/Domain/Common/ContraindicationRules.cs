namespace GymSaaS.Domain.Common;

/// <summary>
/// Vocabulario cerrado de zonas corporales para las contraindicaciones de los ejercicios y las
/// zonas lesionadas declaradas en la evaluacion del socio.
/// </summary>
public static class ContraindicationRules
{
    public static readonly string[] Zones =
    {
        "cuello",
        "hombro",
        "codo",
        "muneca",
        "espalda_baja",
        "cadera",
        "rodilla",
        "tobillo",
        "pie"
    };

    public static string LabelOf(string zone) => (zone ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "cuello" => "Cuello",
        "hombro" => "Hombro",
        "codo" => "Codo",
        "muneca" => "Muñeca",
        "espalda_baja" => "Espalda baja",
        "cadera" => "Cadera",
        "rodilla" => "Rodilla",
        "tobillo" => "Tobillo",
        "pie" => "Pie",
        _ => zone ?? string.Empty
    };

    public static (List<string> Normalized, string? Error) Normalize(IEnumerable<string>? raw)
    {
        var result = new List<string>();
        if (raw is null)
        {
            return (result, null);
        }

        foreach (var item in raw)
        {
            var token = (item ?? string.Empty).Trim().ToLowerInvariant();
            if (token.Length == 0)
            {
                continue;
            }

            if (!Zones.Contains(token))
            {
                return (
                    new List<string>(),
                    $"\"{item?.Trim()}\" no es una zona valida. Zonas: {string.Join(", ", Zones)}.");
            }

            if (!result.Contains(token))
            {
                result.Add(token);
            }
        }

        return (result, null);
    }
}
