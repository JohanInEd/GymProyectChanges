namespace GymSaaS.Application.DTOs.Finance;

/// <summary>
/// <c>MembershipReverted</c> dice si las fechas de la mensualidad volvieron a las de antes del pago. Es
/// false cuando un pago posterior ya las habia movido: entonces recepcion tiene que revisarlas a mano.
/// </summary>
public sealed record VoidResultDto(Guid PaymentId, bool MembershipReverted);
