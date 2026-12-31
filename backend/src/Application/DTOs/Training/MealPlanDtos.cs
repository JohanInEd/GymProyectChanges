namespace GymSaaS.Application.DTOs.Training;

/// <summary>Un plan de alimentacion asignado, tal y como lo pinta la pantalla.</summary>
public sealed record MealPlanDto(
    Guid Id,
    Guid MemberId,
    string MemberName,
    Guid? TrainerId,
    string? TrainerName,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    // Los dias exactos a los que aplica. StartDate y EndDate son el primero y el ultimo, asi que entre
    // medias puede haber dias que no son de este plan.
    IReadOnlyList<DateOnly> Days,
    string? Breakfast,
    string? Lunch,
    string? Dinner,
    string? Notes,
    string? CreatedBy,
    bool Active,
    // Si hoy es uno de sus dias. Lo decide el servidor porque es la unica fecha en la que los dos lados
    // estan de acuerdo: el navegador del socio puede tenerla mal puesta.
    bool CurrentToday,
    DateTimeOffset CreatedAt);

/// <summary>
/// Lo que manda la pantalla al asignar un plan de alimentacion. Los dias son obligatorios: aqui no hay
/// alcance del que deducirlos, se marcan en el calendario o no hay plan.
/// </summary>
public sealed record SaveMealPlanRequest(
    Guid MemberId,
    Guid? TrainerId,
    string? Name,
    IReadOnlyList<DateOnly>? Days,
    string? Breakfast,
    string? Lunch,
    string? Dinner,
    string? Notes);
