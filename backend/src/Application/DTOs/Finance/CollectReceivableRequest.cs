namespace GymSaaS.Application.DTOs.Finance;

/// <summary>Cobra una cuenta por cobrar: el pago pendiente pasa a pagado, sin renovar la mensualidad.</summary>
public sealed record CollectReceivableRequest(
    string? PaymentMethod,
    DateOnly? PaidAt);
