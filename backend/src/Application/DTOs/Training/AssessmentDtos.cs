namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Lo que se pregunta en la evaluacion del socio. La misma forma sirve al socio (desde su app) y al
/// entrenador (desde el perfil). Todo es opcional: un campo vacio es "no sabe" o "no aplica".
/// </summary>
public sealed record SaveAssessmentRequest(
    string? Occupation,
    string? ActivityLevel,
    decimal? SleepHours,
    int? DaysPerWeek,
    string? PreferredSchedule,
    int? SessionMinutes,
    string? OtherActivities,
    string? TrainingExperience,
    string? Injuries,
    string? MedicalConditions,
    string? Medications,
    bool? MedicalClearance,
    string? Goal,
    string? GoalNotes,
    int? MealsPerDay,
    string? Allergies,
    string? DietaryRestrictions,
    decimal? WaterLiters,
    string? Supplements,
    string? EatingNotes,
    IReadOnlyList<string>? InjuredZones = null);

public sealed record AssessmentDto(
    Guid Id,
    string Source,
    string? RecordedBy,
    DateTimeOffset CreatedAt,
    string? Occupation,
    string? ActivityLevel,
    decimal? SleepHours,
    int? DaysPerWeek,
    string? PreferredSchedule,
    int? SessionMinutes,
    string? OtherActivities,
    string? TrainingExperience,
    string? Injuries,
    string? MedicalConditions,
    string? Medications,
    bool? MedicalClearance,
    string? Goal,
    string? GoalNotes,
    int? MealsPerDay,
    string? Allergies,
    string? DietaryRestrictions,
    decimal? WaterLiters,
    string? Supplements,
    string? EatingNotes,
    IReadOnlyList<string>? InjuredZones = null);

/// <summary>
/// Lo que ve el personal. Sin consentimiento <c>ConsentAt</c> es null y la lista va vacia aunque haya
/// evaluaciones guardadas: retirar el consentimiento las oculta. <c>Stale</c> avisa que la ultima tiene
/// mas de 90 dias.
/// </summary>
public sealed record MemberAssessmentsDto(
    Guid MemberId,
    DateTimeOffset? ConsentAt,
    bool Stale,
    IReadOnlyList<AssessmentDto> Assessments);

/// <summary>Lo que ve el socio de si mismo: si ya dio el consentimiento y su ultima evaluacion.</summary>
public sealed record ClientAssessmentDto(DateTimeOffset? ConsentAt, AssessmentDto? Latest);

/// <summary>Marcar una comida de hoy. Status null (o vacio) la desmarca.</summary>
public sealed record SaveMealLogRequest(string? Status, string? Note);

public sealed record MealLogDto(DateOnly Date, string Meal, string Status, string? Note);

public sealed record MemberMealLogDto(DateTimeOffset? ConsentAt, int Days, IReadOnlyList<MealLogDto> Logs);
