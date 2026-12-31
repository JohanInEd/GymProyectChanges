using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Entities;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.Infrastructure.Training;

/// <inheritdoc />
public sealed class MealPlanReadService : IMealPlanReadService
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly IGymClock _gymClock;

    public MealPlanReadService(GymSaaSDbContext dbContext, IGymClock gymClock)
    {
        _dbContext = dbContext;
        _gymClock = gymClock;
    }

    public async Task<IReadOnlyList<MealPlanDto>> ListAsync(
        Guid? memberId,
        Guid? trainerId,
        bool includeInactive,
        bool onlyCurrent,
        CancellationToken cancellationToken)
    {
        var today = _gymClock.Today;
        var query = _dbContext.MealPlans.AsNoTracking().Include(p => p.Member).AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        if (memberId is Guid member && member != Guid.Empty)
        {
            query = query.Where(p => p.MemberId == member);
        }

        if (trainerId is Guid trainer && trainer != Guid.Empty)
        {
            query = query.Where(p => p.TrainerId == trainer);
        }

        if (onlyCurrent)
        {
            // Hoy tiene que ser uno de los dias marcados, no bastar con caer entre el primero y el
            // ultimo: una dieta del lunes, el miercoles y el viernes no rige el martes. La comparacion
            // con StartDate y EndDate va delante porque es la que puede usar el indice; el Contains
            // sobre el array descarta el resto.
            query = query.Where(p => p.StartDate <= today && today <= p.EndDate && p.Days.Contains(today));
        }

        var plans = await query
            .OrderByDescending(p => p.StartDate)
            .ThenByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

        return await ToDtosAsync(plans, today, cancellationToken);
    }

    public async Task<MealPlanDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var plan = await _dbContext.MealPlans
            .AsNoTracking()
            .Include(p => p.Member)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (plan is null)
        {
            return null;
        }

        var today = _gymClock.Today;
        var dtos = await ToDtosAsync(new List<MealPlan> { plan }, today, cancellationToken);
        return dtos[0];
    }

    private async Task<List<MealPlanDto>> ToDtosAsync(
        List<MealPlan> plans,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var trainerIds = plans
            .Where(p => p.TrainerId.HasValue)
            .Select(p => p.TrainerId!.Value)
            .Distinct()
            .ToList();

        // Users no tiene filtro por tenant, pero estos ids salen de filas que si lo tienen, asi que ya
        // son de este gimnasio.
        var trainers = trainerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => trainerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return plans.Select(plan => new MealPlanDto(
            plan.Id,
            plan.MemberId,
            plan.Member?.FullName ?? string.Empty,
            plan.TrainerId,
            plan.TrainerId is Guid trainerId && trainers.TryGetValue(trainerId, out var name) ? name : null,
            plan.Name,
            plan.StartDate,
            plan.EndDate,
            plan.Days,
            plan.Breakfast,
            plan.Lunch,
            plan.Dinner,
            plan.Notes,
            plan.CreatedBy,
            plan.IsActive,
            plan.IsActive && plan.Days.Contains(today),
            plan.CreatedAt)).ToList();
    }
}
