using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Entities;

public sealed class Gym
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }

    // El codigo de 4 digitos que el cliente escribe para entrar a la app (se imprime en recepcion).
    // Es distinto de Slug (identificador de URL, generado del nombre) y de InviteCode (de un solo
    // uso, sirve para registrar el gimnasio, no para entrar). Se guarda como texto para no perder
    // los ceros a la izquierda: "0042" no es 42. Nullable solo por los gimnasios que ya existian
    // antes de esta columna; los nuevos siempre reciben uno en el registro.
    public string? Code { get; set; }
    public string? LegalName { get; set; }
    public string? TaxId { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public bool IsActive { get; set; } = true;

    // SaaS tenant lifecycle (previously frontend-only mock bookkeeping).
    public string? SubscriptionPlan { get; set; }
    public GymApprovalStatus ApprovalStatus { get; set; } = GymApprovalStatus.Approved;
    public DateTimeOffset? TrialEndsAt { get; set; }
    public bool EmailVerified { get; set; }
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Plan> Plans { get; set; } = new List<Plan>();
    public ICollection<Member> Members { get; set; } = new List<Member>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
    public ICollection<User> Users { get; set; } = new List<User>();
}
