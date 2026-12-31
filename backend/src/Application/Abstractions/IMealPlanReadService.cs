using GymSaaS.Application.DTOs.Training;

namespace GymSaaS.Application.Abstractions;

/// <summary>
/// Leer planes de alimentacion ya armados para pintarse. Existe por lo mismo que
/// <see cref="IRoutineReadService"/>: dos controladores necesitan el mismo resultado desde politicas
/// distintas — el entrenador desde <c>/api/meal-plans</c> y el socio desde <c>/api/me/meal-plans</c> —
/// y la regla de "solo cuenta si hoy es uno de los dias marcados" no puede vivir en dos sitios.
/// </summary>
public interface IMealPlanReadService
{
    /// <param name="memberId">Solo los de este socio. Nulo = todos los del gimnasio.</param>
    /// <param name="trainerId">Solo los de este entrenador. Nulo = de cualquiera.</param>
    /// <param name="includeInactive">Incluir tambien los borrados logicamente.</param>
    /// <param name="onlyCurrent">Solo los que incluyen el dia de hoy, que es lo que ve el socio.</param>
    Task<IReadOnlyList<MealPlanDto>> ListAsync(
        Guid? memberId,
        Guid? trainerId,
        bool includeInactive,
        bool onlyCurrent,
        CancellationToken cancellationToken);

    Task<MealPlanDto?> GetAsync(Guid id, CancellationToken cancellationToken);
}
