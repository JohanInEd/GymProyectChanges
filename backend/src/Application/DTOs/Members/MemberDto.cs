namespace GymSaaS.Application.DTOs.Members;

public sealed record MemberDto(
    Guid MemberId,
    string FullName,
    string? Email,
    string? Phone,
    string? Gender,
    DateOnly? BirthDate,
    int? Age,
    Guid? PlanId,
    string? PlanName,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int DaysToExpire,
    string Status,
    string VisualColor,
    string TailwindClass,
    MemberBodyMetricsDto BodyMetrics,
    // El entrenador asignado (8.2, "mis clientes"). El nombre viaja resuelto, igual que PlanName al
    // lado de PlanId: la tabla lo muestra en cada fila y cruzarlo en el cliente con la lista de
    // personal significaria que la etiqueta desaparece si esa lista no se cargo.
    Guid? TrainerId = null,
    string? TrainerName = null,
    // Cuando el socio se dio de alta en el gimnasio (Members.CreatedAt). No es StartDate: renovar una
    // mensualidad vencida mueve StartDate al dia del pago, asi que contar altas por StartDate hacia
    // pasar cada regreso por un socio nuevo y lo borraba del mes en que de verdad entro.
    DateTimeOffset? JoinedAt = null);
