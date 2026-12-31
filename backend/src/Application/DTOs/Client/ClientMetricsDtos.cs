namespace GymSaaS.Application.DTOs.Client;

/// <summary>
/// Métricas consolidadas del socio para la pestaña de Mi Rendimiento.
/// Incluye resumen global, evolución del peso corporal y desglose día a día de entrenamientos.
/// </summary>
public sealed record ClientMetricsResponseDto(
    decimal? CurrentWeightKg,
    decimal? InitialWeightKg,
    int TotalDaysTrained,
    int AverageDurationMinutes,
    int AdherencePercent,
    IReadOnlyList<WeightHistoryPointDto> WeightHistory,
    IReadOnlyList<ClientDayWorkoutMetricsDto> Days);

/// <summary>Punto de datos en la curva de peso corporal del socio.</summary>
public sealed record WeightHistoryPointDto(
    DateOnly Date,
    decimal WeightKg);

/// <summary>Resumen de un día concreto de entrenamiento: duración en minutos, series y ejercicios.</summary>
public sealed record ClientDayWorkoutMetricsDto(
    DateOnly Date,
    int? DurationMinutes,
    int TotalAssignedSets,
    int TotalCompletedSets,
    string Status,
    IReadOnlyList<ClientDayExerciseMetricsDto> Exercises);

/// <summary>Estado de un ejercicio en un día concreto: asignado vs cumplido y carga máxima.</summary>
public sealed record ClientDayExerciseMetricsDto(
    Guid ExerciseId,
    string ExerciseName,
    string? PrimaryMuscleGroup,
    int AssignedSets,
    int CompletedSets,
    string Status,
    decimal? MaxWeightKg);
