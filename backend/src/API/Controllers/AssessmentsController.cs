using System.Security.Claims;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using GymSaaS.Infrastructure.Training;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.API.Controllers;

/// <summary>
/// La evaluacion del socio y su registro de comidas, del lado del personal.
/// <para>
/// Politica TrainingAuthor: propietario, administrador y entrenador (el entrenador solo de sus socios
/// asignados; a cualquier otro, 404). Recepcion no entra: son datos de salud y no los necesita para su
/// trabajo.
/// </para>
/// <para>
/// Todo depende del consentimiento del socio (<see cref="Member.HealthDataConsentAt"/>), que solo da el
/// socio desde su app. Sin el, las lecturas vuelven vacias y las escrituras se rechazan con 409.
/// </para>
/// </summary>
[ApiController]
[Route("api/members/{memberId:guid}")]
[Authorize(Policy = "TrainingAuthor")]
public sealed class AssessmentsController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IGymClock _gymClock;

    public AssessmentsController(GymSaaSDbContext dbContext, ITenantProvider tenantProvider, IGymClock gymClock)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _gymClock = gymClock;
    }

    private string CurrentUserName => User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";

    private Guid? CurrentTrainerId =>
        User.IsInRole(nameof(Role.Trainer)) && Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id
            : null;

    /// <summary>Las evaluaciones del socio, de la mas reciente a la mas antigua.</summary>
    [HttpGet("assessments")]
    public async Task<ActionResult<MemberAssessmentsDto>> GetAssessments(Guid memberId, CancellationToken cancellationToken)
    {
        var member = await FindMemberAsync(memberId, cancellationToken);
        if (member is null)
        {
            return NotFound("El socio no existe o no esta asignado a ti.");
        }

        if (member.HealthDataConsentAt is null)
        {
            return Ok(new MemberAssessmentsDto(member.Id, null, false, Array.Empty<AssessmentDto>()));
        }

        var assessments = await _dbContext.MemberAssessments
            .AsNoTracking()
            .Where(a => a.MemberId == memberId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(cancellationToken);

        var latest = assessments.FirstOrDefault();
        var stale = latest is not null
            && _gymClock.DateOf(latest.CreatedAt).AddDays(AssessmentRules.StaleAfterDays) < _gymClock.Today;

        return Ok(new MemberAssessmentsDto(
            member.Id,
            member.HealthDataConsentAt,
            stale,
            assessments.Select(AssessmentMapping.ToDto).ToList()));
    }

    /// <summary>Una evaluacion nueva llenada por el entrenador (la primera sesion, o una re-evaluacion).</summary>
    [HttpPost("assessments")]
    public async Task<ActionResult<MemberAssessmentsDto>> CreateAssessment(
        Guid memberId,
        SaveAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var member = await FindMemberAsync(memberId, cancellationToken);
        if (member is null)
        {
            return NotFound("El socio no existe o no esta asignado a ti.");
        }

        if (member.HealthDataConsentAt is null)
        {
            return Conflict("El socio todavia no dio su consentimiento. Se lo pide la app la proxima vez que entre.");
        }

        var assessment = new MemberAssessment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            MemberId = member.Id,
            Source = AssessmentRules.SourceTrainer,
            RecordedBy = CurrentUserName
        };

        var error = AssessmentMapping.Apply(request, assessment);
        if (error is not null)
        {
            return BadRequest(error);
        }

        _dbContext.MemberAssessments.Add(assessment);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await GetAssessments(memberId, cancellationToken);
    }

    /// <summary>Lo que el socio marco de su dieta en los ultimos dias (por defecto 30).</summary>
    [HttpGet("meals")]
    public async Task<ActionResult<MemberMealLogDto>> GetMeals(
        Guid memberId,
        [FromQuery] int? days,
        CancellationToken cancellationToken)
    {
        var member = await FindMemberAsync(memberId, cancellationToken);
        if (member is null)
        {
            return NotFound("El socio no existe o no esta asignado a ti.");
        }

        var window = Math.Clamp(days ?? 30, 1, AssessmentRules.MealLogMaxDays);
        if (member.HealthDataConsentAt is null)
        {
            return Ok(new MemberMealLogDto(null, window, Array.Empty<MealLogDto>()));
        }

        var since = _gymClock.Today.AddDays(-(window - 1));
        var logs = await _dbContext.MealLogs
            .AsNoTracking()
            .Where(l => l.MemberId == memberId && l.Date >= since)
            .OrderByDescending(l => l.Date)
            .ToListAsync(cancellationToken);

        return Ok(new MemberMealLogDto(member.HealthDataConsentAt, window, logs.Select(AssessmentMapping.ToDto).ToList()));
    }

    private async Task<Member?> FindMemberAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members
            .AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == memberId && m.IsActive, cancellationToken);

        if (member is null || (CurrentTrainerId is Guid trainerId && member.TrainerId != trainerId))
        {
            return null;
        }

        return member;
    }
}
