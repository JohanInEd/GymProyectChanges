using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// La evaluacion del socio: como es su dia, su salud y como come. Es lo que el entrenador necesita antes
/// de recetar una rutina o una dieta, y lo que hasta ahora no estaba en ninguna parte.
/// <para>
/// Una fila por evaluacion, nunca se sobrescribe: se repite cada pocos meses y compararlas es parte del
/// seguimiento. La puede llenar el socio desde su app o el entrenador en la primera sesion
/// (<see cref="Source"/>), pero en los dos casos solo despues de que el socio dio su consentimiento
/// (<see cref="Member.HealthDataConsentAt"/>).
/// </para>
/// <para>
/// Casi todo es texto libre u opcion simple a proposito: es una entrevista, no un formulario medico, y
/// cada campo vacio es una respuesta valida ("no sabe", "no aplica").
/// </para>
/// </summary>
public sealed class MemberAssessment : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid MemberId { get; set; }

    /// <summary>"Member" si la lleno el socio en su app, "Trainer" si la lleno el personal.</summary>
    public required string Source { get; set; }

    public string? RecordedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // ---- su dia -----------------------------------------------------------------------------------
    public string? Occupation { get; set; }
    /// <summary>Sedentario, Ligero, Moderado, Activo, MuyActivo (ver AssessmentRules.ActivityLevels).</summary>
    public string? ActivityLevel { get; set; }
    public decimal? SleepHours { get; set; }
    public int? DaysPerWeek { get; set; }
    /// <summary>Manana, Tarde, Noche o Variable.</summary>
    public string? PreferredSchedule { get; set; }
    public int? SessionMinutes { get; set; }
    public string? OtherActivities { get; set; }
    /// <summary>Ninguna, MenosDe6Meses, De6a24Meses, MasDe2Anos.</summary>
    public string? TrainingExperience { get; set; }

    // ---- salud --------------------------------------------------------------------------------------
    public string? Injuries { get; set; }
    public List<string> InjuredZones { get; set; } = new();
    public string? MedicalConditions { get; set; }
    public string? Medications { get; set; }
    public bool? MedicalClearance { get; set; }

    // ---- objetivo -----------------------------------------------------------------------------------
    /// <summary>PerderGrasa, GanarMasa, Fuerza, Salud, Rendimiento.</summary>
    public string? Goal { get; set; }
    public string? GoalNotes { get; set; }

    // ---- alimentacion -------------------------------------------------------------------------------
    public int? MealsPerDay { get; set; }
    public string? Allergies { get; set; }
    public string? DietaryRestrictions { get; set; }
    public decimal? WaterLiters { get; set; }
    public string? Supplements { get; set; }
    public string? EatingNotes { get; set; }

    public Member? Member { get; set; }
}
