namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Lo que el socio hizo de verdad, serie por serie, para la pantalla del entrenador ("Registro del
/// socio"). La adherencia dice cuantas series de las mandadas se hicieron; esto dice con que peso y
/// cuantas repeticiones, y si dolio — lo que hace falta para decidir si subir o bajar la carga.
/// </summary>
public sealed record MemberTrainingLogDto(
    Guid MemberId,
    string MemberName,
    int Days,
    // Solo los dias en que marco algo, del mas reciente al mas antiguo.
    IReadOnlyList<TrainingLogDayDto> Sessions,
    // Por ejercicio: el maximo de cada dia, para ver si progresa.
    IReadOnlyList<ExerciseProgressionDto> Progression);

public sealed record TrainingLogDayDto(
    DateOnly Date,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    IReadOnlyList<TrainingLogExerciseDto> Exercises);

public sealed record TrainingLogExerciseDto(
    Guid RoutineExerciseId,
    Guid ExerciseId,
    string ExerciseName,
    // Lo mandado: series, repeticiones (texto, "8-10") y peso sugerido.
    int PrescribedSets,
    string PrescribedReps,
    decimal? TargetWeightKg,
    int? Rpe,
    bool Pain,
    IReadOnlyList<WorkoutSetDto> Sets);

public sealed record ExerciseProgressionDto(
    Guid ExerciseId,
    string ExerciseName,
    decimal? BestWeightKg,
    DateOnly? BestWeightDate,
    IReadOnlyList<ExerciseProgressionPointDto> Points);

/// <summary>Un dia de un ejercicio: el peso mas alto movido y el volumen (suma de peso x repeticiones).</summary>
public sealed record ExerciseProgressionPointDto(DateOnly Date, decimal? MaxWeightKg, decimal VolumeKg);
