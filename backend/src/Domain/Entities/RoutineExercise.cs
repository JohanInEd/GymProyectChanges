using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// Un ejercicio dentro de una rutina, con la prescripcion del entrenador
/// (especificacion 4.4: rutina_ejercicios).
/// </summary>
public sealed class RoutineExercise : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid RoutineId { get; set; }
    public Guid ExerciseId { get; set; }

    /// <summary>
    /// El dia concreto al que toca, que tiene que ser uno de los de <see cref="Routine.Days"/>. Null
    /// significa "todos los dias de la rutina", que es lo normal en una rutina de un solo dia y en un
    /// circuito que se repite.
    /// <para>
    /// Era el dia de la semana (1 = lunes ... 7 = domingo) hasta que el calendario permitio marcar
    /// dias sueltos. Con dias sueltos el numero de la semana deja de bastar: si el entrenador marca el
    /// domingo 2 y el domingo 30, "domingo" no puede decir que el 2 toca pierna y el 30 pecho, y peor
    /// aun, se podia asignar un ejercicio a un martes que no estaba entre los dias marcados y el socio
    /// no lo veia nunca.
    /// </para>
    /// </summary>
    public DateOnly? Date { get; set; }

    public int Sets { get; set; }

    /// <summary>
    /// Texto y no un entero: "8-10", "al fallo" y "30 seg" son prescripciones reales que un numero no
    /// puede representar, y obligar a escribir 10 donde el entrenador quiso decir otra cosa convierte
    /// el dato en ruido. El tope de longitud esta en <see cref="RoutineRules.RepsMaxLength"/>.
    /// </summary>
    public required string Reps { get; set; }

    public int? RestSeconds { get; set; }

    /// <summary>
    /// El peso con el que el entrenador quiere que empiece, si lo indico. Es una sugerencia y no un
    /// tope: el socio apunta en cada serie el que de verdad movio (<see cref="WorkoutSet.WeightKg"/>), que
    /// puede subir de una serie a otra. Null en los ejercicios sin carga (dominadas, plancha).
    /// </summary>
    public decimal? TargetWeightKg { get; set; }

    public string? Notes { get; set; }

    /// <summary>El orden en que el entrenador los puso; es el orden en que el socio los hace.</summary>
    public int Position { get; set; }

    public Routine? Routine { get; set; }
    public Exercise? Exercise { get; set; }
}
