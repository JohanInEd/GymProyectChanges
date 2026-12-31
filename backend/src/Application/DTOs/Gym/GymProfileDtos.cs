namespace GymSaaS.Application.DTOs.Gym;

public sealed record GymProfileDto(
    string GymName,
    // El codigo de 4 digitos que los socios escriben para entrar. Se muestra en Configuracion
    // porque es lo que recepcion tiene que dictarles; no se puede editar desde la UI.
    string? Code,
    string? Country,
    string? City,
    string? Phone,
    string? Email,
    string? SubscriptionPlan,
    string ApprovalStatus,
    DateTimeOffset? TrialEndsAt,
    bool EmailVerified,
    string AdminName,
    string AdminEmail,
    string AdminRole,
    // Lets the UI warn before the user hits a rejected write. "full" or "readOnly".
    string AccessLevel,
    string? AccessReason,
    DateOnly? SubscriptionEndsAt,
    string? LogoUrl = null);

public sealed record GymLogoResponse(string? LogoUrl);

public sealed record UpdateGymProfileRequest(
    string? GymName,
    string? Country,
    string? City,
    string? Phone,
    string? AdminName);
