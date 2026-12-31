namespace GymSaaS.Domain.Common;

/// <summary>
/// Los limites de un plan de alimentacion. Los dias salen de <see cref="TrainingDayRules"/>, que es el
/// mismo calendario con el que se asignan las rutinas.
/// </summary>
public static class MealPlanRules
{
    public const int NameMaxLength = 120;
    public const int NotesMaxLength = 500;

    /// <summary>
    /// Tope de cada comida. Da para un menu escrito con detalle (cantidades, alternativas) sin que una
    /// sola peticion pueda meter un documento entero en una columna que se lee en cada consulta.
    /// </summary>
    public const int MealMaxLength = 1000;

    public const string DefaultName = "Plan de alimentacion";
}
