using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;

namespace GymSaaS.Infrastructure.Training;

/// <summary>
/// La validacion y el paso de la evaluacion entre la peticion, la entidad y el DTO. Vive en un solo lugar
/// porque la llenan dos pantallas (la del socio y la del entrenador) y las dos tienen que aceptar y
/// rechazar exactamente lo mismo.
/// </summary>
public static class AssessmentMapping
{
    /// <summary>Copia la peticion a la entidad. Devuelve un mensaje si algo no es valido.</summary>
    public static string? Apply(SaveAssessmentRequest request, MemberAssessment target)
    {
        string? Option(string[] options, string? value, string label, out string? error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(value)) return null;
            var match = AssessmentRules.Match(options, value);
            if (match is null) error = $"{label} no es una opcion valida.";
            return match;
        }

        string? Text(string? value, int max, string label, ref string? error)
        {
            var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (clean is not null && clean.Length > max && error is null)
            {
                error = $"{label} no puede superar {max} caracteres.";
            }

            return clean;
        }

        if (request.SleepHours is < 0 or > 24) return "Las horas de sueno deben estar entre 0 y 24.";
        if (request.DaysPerWeek is < 0 or > 7) return "Los dias por semana deben estar entre 0 y 7.";
        if (request.SessionMinutes is < 0 or > 600) return "Los minutos por sesion deben estar entre 0 y 600.";
        if (request.MealsPerDay is < 0 or > 12) return "Las comidas al dia deben estar entre 0 y 12.";
        if (request.WaterLiters is < 0 or > 15) return "Los litros de agua deben estar entre 0 y 15.";

        var activity = Option(AssessmentRules.ActivityLevels, request.ActivityLevel, "El nivel de actividad", out var e1);
        var schedule = Option(AssessmentRules.Schedules, request.PreferredSchedule, "El horario", out var e2);
        var experience = Option(AssessmentRules.Experiences, request.TrainingExperience, "La experiencia", out var e3);
        var goal = Option(AssessmentRules.Goals, request.Goal, "El objetivo", out var e4);
        var optionError = e1 ?? e2 ?? e3 ?? e4;
        if (optionError is not null) return optionError;

        var (injuredZones, zonesError) = ContraindicationRules.Normalize(request.InjuredZones);
        if (zonesError is not null) return zonesError;

        string? error = null;
        target.Occupation = Text(request.Occupation, AssessmentRules.ShortTextMaxLength, "La ocupacion", ref error);
        target.ActivityLevel = activity;
        target.SleepHours = request.SleepHours;
        target.DaysPerWeek = request.DaysPerWeek;
        target.PreferredSchedule = schedule;
        target.SessionMinutes = request.SessionMinutes;
        target.OtherActivities = Text(request.OtherActivities, AssessmentRules.TextMaxLength, "Otras actividades", ref error);
        target.TrainingExperience = experience;
        target.Injuries = Text(request.Injuries, AssessmentRules.TextMaxLength, "Lesiones", ref error);
        target.InjuredZones = injuredZones;
        target.MedicalConditions = Text(request.MedicalConditions, AssessmentRules.TextMaxLength, "Condiciones medicas", ref error);
        target.Medications = Text(request.Medications, AssessmentRules.TextMaxLength, "Medicamentos", ref error);
        target.MedicalClearance = request.MedicalClearance;
        target.Goal = goal;
        target.GoalNotes = Text(request.GoalNotes, AssessmentRules.TextMaxLength, "El detalle del objetivo", ref error);
        target.MealsPerDay = request.MealsPerDay;
        target.Allergies = Text(request.Allergies, AssessmentRules.TextMaxLength, "Alergias", ref error);
        target.DietaryRestrictions = Text(request.DietaryRestrictions, AssessmentRules.TextMaxLength, "Restricciones", ref error);
        target.WaterLiters = request.WaterLiters;
        target.Supplements = Text(request.Supplements, AssessmentRules.TextMaxLength, "Suplementos", ref error);
        target.EatingNotes = Text(request.EatingNotes, AssessmentRules.TextMaxLength, "Notas de alimentacion", ref error);
        return error;
    }

    public static AssessmentDto ToDto(MemberAssessment a) =>
        new(
            a.Id,
            a.Source,
            a.RecordedBy,
            a.CreatedAt,
            a.Occupation,
            a.ActivityLevel,
            a.SleepHours,
            a.DaysPerWeek,
            a.PreferredSchedule,
            a.SessionMinutes,
            a.OtherActivities,
            a.TrainingExperience,
            a.Injuries,
            a.MedicalConditions,
            a.Medications,
            a.MedicalClearance,
            a.Goal,
            a.GoalNotes,
            a.MealsPerDay,
            a.Allergies,
            a.DietaryRestrictions,
            a.WaterLiters,
            a.Supplements,
            a.EatingNotes,
            a.InjuredZones);

    public static MealLogDto ToDto(MealLog log) => new(log.Date, log.Meal, log.Status, log.Note);
}
