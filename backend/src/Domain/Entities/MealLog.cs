using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// Lo que el socio dice que comio de su dieta en un dia: una fila por comida (desayuno, almuerzo, cena).
/// <para>
/// La dieta (<see cref="MealPlan"/>) es lo que el entrenador receta; esto es si se cumplio. Sin esta
/// tabla el entrenador no tenia forma de saber si una dieta funcionaba o simplemente no se seguia. Se
/// guarda solo con el consentimiento del socio, igual que la evaluacion.
/// </para>
/// </summary>
public sealed class MealLog : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid MemberId { get; set; }

    /// <summary>El dia del gimnasio (IGymClock), lo decide el servidor.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Breakfast, Lunch o Dinner.</summary>
    public required string Meal { get; set; }

    /// <summary>Done (lo cumplio), Partial (a medias) o Skipped (no).</summary>
    public required string Status { get; set; }

    /// <summary>Lo que comio de verdad, si quiso contarlo.</summary>
    public string? Note { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Member? Member { get; set; }
}
