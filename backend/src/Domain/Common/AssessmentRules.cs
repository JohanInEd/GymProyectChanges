namespace GymSaaS.Domain.Common;

/// <summary>
/// Las opciones y los topes de la evaluacion del socio y del registro de comidas. Las opciones se
/// guardan como texto (no como enum de base de datos) para poder agregar una sin migracion; aqui esta la
/// lista que el servidor acepta.
/// </summary>
public static class AssessmentRules
{
    public const string SourceMember = "Member";
    public const string SourceTrainer = "Trainer";

    public const int TextMaxLength = 500;
    public const int ShortTextMaxLength = 120;

    /// <summary>Despues de esto la evaluacion se considera vieja y conviene repetirla.</summary>
    public const int StaleAfterDays = 90;

    public static readonly string[] ActivityLevels = { "Sedentario", "Ligero", "Moderado", "Activo", "MuyActivo" };
    public static readonly string[] Schedules = { "Manana", "Tarde", "Noche", "Variable" };
    public static readonly string[] Experiences = { "Ninguna", "MenosDe6Meses", "De6a24Meses", "MasDe2Anos" };
    public static readonly string[] Goals = { "PerderGrasa", "GanarMasa", "Fuerza", "Salud", "Rendimiento" };

    public static readonly string[] Meals = { "Breakfast", "Lunch", "Dinner" };
    public static readonly string[] MealStatuses = { "Done", "Partial", "Skipped" };

    public const int MealLogMaxDays = 90;

    /// <summary>La opcion tal como esta en la lista (sin distinguir mayusculas), o null si no es valida.</summary>
    public static string? Match(string[] options, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return options.FirstOrDefault(option => string.Equals(option, trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
