using GymSaaS.Domain.Common;
using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Entities;

public sealed class Payment : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid MemberId { get; set; }
    public Guid SubscriptionId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? Provider { get; set; }
    public string? ProviderReference { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PaidAt { get; set; }

    // Anular no borra: el pago deja de contar como ingreso y de aparecer en Finanzas, pero la fila
    // queda como rastro de quien lo anulo y cuando. Sin esto la unica correccion posible era SQL.
    public DateTimeOffset? VoidedAt { get; set; }
    public string? VoidedBy { get; set; }

    // Las fechas y el estado de la mensualidad antes de que este pago la renovara. Anular el pago
    // las devuelve, siempre que ningun pago posterior las haya movido otra vez. Nulas en los pagos
    // que no renuevan (el de la inscripcion, el cobro de una cuenta por cobrar).
    public DateOnly? PreviousStartDate { get; set; }
    public DateOnly? PreviousEndDate { get; set; }
    public SubscriptionStatus? PreviousSubscriptionStatus { get; set; }
    public DateOnly? RenewedEndDate { get; set; }

    public Member? Member { get; set; }
    public Subscription? Subscription { get; set; }
}
