namespace GymSaaS.Application.DTOs.Finance;

public sealed record RegisterPaymentRequest(
    Guid MemberId,
    decimal Amount,
    string? PaymentMethod,
    DateOnly? PaidAt,
    // Lo genera el cliente una vez por intento de cobro y lo repite en los reintentos. Si el pago ya
    // existe se devuelve el mismo en lugar de cobrar dos veces: un doble clic o un reintento sobre el
    // wifi del gimnasio ya no duplican el ingreso.
    Guid? PaymentId = null,
    // Renovar puede cambiar de plan. El servidor aplica la duracion del plan nuevo; antes el cliente lo
    // hacia con un PUT aparte que pisaba las fechas que el servidor acababa de calcular.
    string? PlanName = null);
