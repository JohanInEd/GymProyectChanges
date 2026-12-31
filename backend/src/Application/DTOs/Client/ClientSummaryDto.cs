namespace GymSaaS.Application.DTOs.Client;

/// <summary>
/// Lo que el socio ve de si mismo al entrar. Solo lo suyo: no incluye nada del gimnasio ni de
/// otros socios.
/// </summary>
public sealed record ClientSummaryDto(
    Guid MemberId,
    string FullName,
    string? Email,
    string GymName,
    string? PlanName,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int DaysToExpire,
    string Status,
    string TailwindClass,
    string? GymLogoUrl = null);
