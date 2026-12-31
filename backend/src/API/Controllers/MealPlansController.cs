using System.Security.Claims;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.API.Controllers;

/// <summary>
/// Los planes de alimentacion que el entrenador le asigna a un socio (especificacion 4.5).
/// <para>
/// Misma politica que las rutinas (<c>TrainingAuthor</c>: propietario, administrador y entrenador) y
/// mismas decisiones, que ya estan justificadas en <see cref="RoutinesController"/>: los dias los
/// marca el calendario y de ellos salen las fechas, no hay endpoint de edicion (corregir es quitar y
/// volver a asignar, para que no se pierda lo que el socio ya vio) y el borrado es logico.
/// </para>
/// </summary>
[ApiController]
[Route("api/meal-plans")]
[Authorize(Policy = "TrainingAuthor")]
public sealed class MealPlansController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IMealPlanReadService _mealPlans;

    public MealPlansController(
        GymSaaSDbContext dbContext,
        ITenantProvider tenantProvider,
        IMealPlanReadService mealPlans)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _mealPlans = mealPlans;
    }

    private string CurrentUserName => User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;

    private Guid? CurrentTrainerId =>
        User.IsInRole(nameof(Role.Trainer)) && Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id
            : null;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MealPlanDto>>> GetAll(
        [FromQuery] Guid? memberId,
        [FromQuery] Guid? trainerId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var currentTrainer = CurrentTrainerId;
        if (currentTrainer.HasValue && memberId.HasValue)
        {
            var isAssigned = await _dbContext.Members.AnyAsync(
                m => m.Id == memberId.Value && m.TrainerId == currentTrainer.Value && m.IsActive,
                cancellationToken);
            if (!isAssigned)
            {
                return Ok(Array.Empty<MealPlanDto>());
            }
        }

        var plans = await _mealPlans.ListAsync(
            memberId, currentTrainer ?? trainerId, includeInactive, onlyCurrent: false, cancellationToken);

        if (currentTrainer.HasValue && !memberId.HasValue)
        {
            var assignedMemberIds = await _dbContext.Members
                .Where(m => m.TrainerId == currentTrainer.Value && m.IsActive)
                .Select(m => m.Id)
                .ToListAsync(cancellationToken);

            plans = plans.Where(p => assignedMemberIds.Contains(p.MemberId)).ToList();
        }

        return Ok(plans);
    }

    [HttpPost]
    public async Task<ActionResult<MealPlanDto>> Create(
        SaveMealPlanRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.CurrentTenantId;

        // El filtro por tenant hace la isolacion: el id de un socio de otro gimnasio no existe aqui.
        var member = await _dbContext.Members
            .AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == request.MemberId && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound("El socio no existe en este gimnasio.");
        }

        if (CurrentTrainerId is Guid currentTrainerId && member.TrainerId != currentTrainerId)
        {
            return BadRequest("Solo puedes asignar planes de alimentacion a tus miembros asignados.");
        }

        if (request.Days is not { Count: > 0 })
        {
            return BadRequest("Marca en el calendario al menos un dia para el plan de alimentacion.");
        }

        var days = TrainingDayRules.Normalize(request.Days);

        if (days.Count > TrainingDayRules.MaxDays)
        {
            return BadRequest($"Un plan de alimentacion no puede tener mas de {TrainingDayRules.MaxDays} dias marcados.");
        }

        if (TrainingDayRules.Span(days) > TrainingDayRules.MaxSpanDays)
        {
            return BadRequest($"Del primer al ultimo dia marcado no puede haber mas de {TrainingDayRules.MaxSpanDays} dias.");
        }

        var breakfast = Clean(request.Breakfast);
        var lunch = Clean(request.Lunch);
        var dinner = Clean(request.Dinner);

        // Las tres vacias no son un plan: seria una tarjeta en blanco en el telefono del socio, con la
        // apariencia de que alguien le mando algo.
        if (breakfast is null && lunch is null && dinner is null)
        {
            return BadRequest("Escribe al menos una de las tres comidas: desayuno, almuerzo o cena.");
        }

        foreach (var (meal, label) in new[] { (breakfast, "El desayuno"), (lunch, "El almuerzo"), (dinner, "La cena") })
        {
            if (meal is not null && meal.Length > MealPlanRules.MealMaxLength)
            {
                return BadRequest($"{label} no puede superar {MealPlanRules.MealMaxLength} caracteres.");
            }
        }

        var name = Clean(request.Name) ?? MealPlanRules.DefaultName;
        if (name.Length > MealPlanRules.NameMaxLength)
        {
            return BadRequest($"El nombre no puede superar {MealPlanRules.NameMaxLength} caracteres.");
        }

        var notes = Clean(request.Notes);
        if (notes is not null && notes.Length > MealPlanRules.NotesMaxLength)
        {
            return BadRequest($"La nota no puede superar {MealPlanRules.NotesMaxLength} caracteres.");
        }

        var trainer = await ResolveTrainerAsync(request.TrainerId, member.TrainerId, tenantId, cancellationToken);
        if (trainer.Error is not null)
        {
            return BadRequest(trainer.Error);
        }

        var plan = new MealPlan
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            MemberId = member.Id,
            TrainerId = trainer.TrainerId,
            Name = name,
            Days = days,
            StartDate = days[0],
            EndDate = days[^1],
            Breakfast = breakfast,
            Lunch = lunch,
            Dinner = dinner,
            Notes = notes,
            CreatedBy = CurrentUserName
        };

        _dbContext.MealPlans.Add(plan);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var saved = await _mealPlans.GetAsync(plan.Id, cancellationToken);
        return saved is null ? NotFound() : Ok(saved);
    }

    /// <summary>
    /// Borrado logico: el plan sale de la pantalla y del telefono del socio, pero la fila se queda,
    /// porque es el registro de que se le asigno y cuando.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var plan = await _dbContext.MealPlans
            .Include(p => p.Member)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (plan is null)
        {
            return NotFound();
        }

        if (CurrentTrainerId is Guid currentTrainerId && plan.Member?.TrainerId != currentTrainerId)
        {
            return Forbid();
        }

        plan.IsActive = false;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    // ---- helpers ---------------------------------------------------------------------------------

    /// <summary>
    /// A quien se le atribuye, con la misma regla que la rutina: el entrenador que se pidio, y si no
    /// llego ninguno el que ya tiene asignado el socio; si quien lo crea es entrenador y no hay ni uno
    /// ni otro, el mismo.
    /// </summary>
    private async Task<(Guid? TrainerId, string? Error)> ResolveTrainerAsync(
        Guid? requested,
        Guid? memberTrainerId,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var candidate = requested ?? memberTrainerId;

        if (candidate is null && User.IsInRole(nameof(Role.Trainer)))
        {
            candidate = CurrentUserId;
        }

        if (candidate is not Guid trainerId || trainerId == Guid.Empty)
        {
            return (null, null);
        }

        // Users no tiene filtro por tenant (el login resuelve el gimnasio desde el correo), asi que el
        // gimnasio va en la condicion a mano: sin el, un id copiado de otro gimnasio quedaria guardado.
        var isTrainer = await _dbContext.Users.AnyAsync(
            u => u.Id == trainerId && u.TenantId == tenantId && u.Role == Role.Trainer,
            cancellationToken);

        return isTrainer
            ? (trainerId, null)
            : (null, "El entrenador no existe en este gimnasio o no tiene rol de entrenador.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
