namespace GymSaaS.Domain.Common;

/// <summary>
/// Los limites de lo que el socio registra cuando entrena. Las series por ejercicio no estan aqui: el
/// tope real es <see cref="RoutineExercise.Sets"/>, lo que le mando el entrenador, y
/// <see cref="RoutineRules.MaxSets"/> es el tope de eso.
/// <para>
/// El peso y las repeticiones son topes de absurdo, no de negocio: existen para que un cero de mas al
/// teclear no entre en la tabla y despues aparezca en una grafica de progreso que el socio no puede
/// corregir. El record del mundo de peso muerto anda por los 500 kg, asi que cualquier cosa por encima
/// es un error de tecleo con total seguridad.
/// </para>
/// </summary>
public static class WorkoutRules
{
    public const decimal MaxWeightKg = 500m;

    public const int MaxReps = 500;

    /// <summary>Esfuerzo percibido (RPE): la escala de 1 a 10 que usan los entrenadores.</summary>
    public const int MinRpe = 1;
    public const int MaxRpe = 10;

    /// <summary>
    /// Hasta donde se mira atras para "la vez pasada" de un ejercicio. Medio ano: alguien que vuelve de
    /// vacaciones sigue viendo su ultimo peso, y la consulta no recorre el historial entero.
    /// </summary>
    public const int PreviousLookbackDays = 180;

    /// <summary>
    /// Cuanto historial de cumplimiento se devuelve de una vez, y el tope que se puede pedir. Mismos
    /// numeros que <see cref="RoutineRules.HistoryDefaultDays"/> a proposito: las dos ventanas se leen
    /// juntas en la misma pantalla ("esto me mandaron / esto hice"), y si una fuera mas corta que la
    /// otra habria dias con prescripcion y sin cumplimiento que pareceria que se fallaron.
    /// </summary>
    public const int HistoryDefaultDays = RoutineRules.HistoryDefaultDays;

    public const int HistoryMaxDays = RoutineRules.HistoryMaxDays;
}
