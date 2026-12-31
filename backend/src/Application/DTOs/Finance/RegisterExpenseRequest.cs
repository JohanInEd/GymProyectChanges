namespace GymSaaS.Application.DTOs.Finance;

public sealed record RegisterExpenseRequest(
    string Category,
    string? Description,
    decimal Amount,
    DateOnly? ExpenseDate,
    string? PaymentMethod,
    string? Provider,
    // Igual que PaymentId en RegisterPaymentRequest: el reintento de un gasto ya guardado lo devuelve
    // en lugar de registrarlo dos veces.
    Guid? ExpenseId = null);
