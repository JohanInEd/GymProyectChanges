using System.Security.Claims;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Client;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Application.Services;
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
/// Lo que el socio consulta de si mismo. Es el primer controlador con la politica "Client": el
/// personal no entra aqui y el socio no entra a ningun otro.
/// <para>
/// Ningun id llega por la ruta a proposito. El socio del que se habla siempre sale de
/// User.MemberId del token, asi que no hay forma de pedir la ficha de otro cambiando un numero en
/// la URL. Encima, Members tiene filtro por tenant y el tenant tambien sale del token.
/// </para>
/// <para>
/// La rutina esta en <see cref="Routines"/> y el plan de alimentacion en <see cref="MealPlans"/>: los
/// dos resuelven el socio desde el token y devuelven solo lo que le toca hoy.
/// </para>
/// </summary>
[ApiController]
[Route("api/me")]
[Authorize(Policy = "Client")]
public sealed class ClientController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly IMembershipStatusService _membershipStatusService;
    private readonly IRoutineReadService _routines;
    private readonly IMealPlanReadService _mealPlans;
    private readonly ITenantProvider _tenantProvider;
    private readonly IGymClock _gymClock;

    public ClientController(
        GymSaaSDbContext dbContext,
        IMembershipStatusService membershipStatusService,
        IRoutineReadService routines,
        IMealPlanReadService mealPlans,
        ITenantProvider tenantProvider,
        IGymClock gymClock)
    {
        _dbContext = dbContext;
        _membershipStatusService = membershipStatusService;
        _routines = routines;
        _mealPlans = mealPlans;
        _tenantProvider = tenantProvider;
        _gymClock = gymClock;
    }

    /// <summary>
    /// Si un ejercicio de rutina toca ese dia: el dia es uno de los de la rutina y el ejercicio es de
    /// todos sus dias (sin fecha) o de ese en concreto. Es la misma regla con la que se arma la sesion.
    /// </summary>
    private static bool IsDueOn(IEnumerable<DateOnly> routineDays, DateOnly? exerciseDate, DateOnly day) =>
        routineDays.Contains(day) && (exerciseDate is null || exerciseDate == day);

    /// <summary>
    /// El socio del token, o null si la cuenta no tiene ficha enlazada. Los endpoints de mas arriba
    /// repiten esta consulta escrita a mano; se quedan como estan porque estan probados y funcionan.
    /// </summary>
    private async Task<Guid?> CurrentMemberIdAsync(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return null;
        }

        var memberId = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => u.MemberId)
            .SingleOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return null;
        }

        // La ficha tambien tiene que seguir activa. Dar de baja al socio ahora desactiva su cuenta,
        // pero las cuentas creadas antes de ese cambio siguen vivas sobre fichas ya eliminadas, y
        // sin esta comprobacion conservan rutinas, dieta y registro de entrenamiento para siempre.
        var memberIsActive = await _dbContext.Members
            .AsNoTracking()
            .AnyAsync(m => m.Id == memberId && m.IsActive, cancellationToken);

        return memberIsActive ? memberId : null;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ClientSummaryDto>> Summary(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return Unauthorized();
        }

        var account = await _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);

        if (account?.MemberId is null)
        {
            // Cuenta de socio sin ficha: no deberia existir (solo se crean desde
            // POST /api/members/{id}/access, que siempre la enlaza), pero si aparece una es mejor
            // devolver 404 que reventar.
            return NotFound();
        }

        var member = await _dbContext.Members
            .AsNoTracking()
            .Include(m => m.Subscriptions)
                .ThenInclude(s => s.Plan)
            .SingleOrDefaultAsync(m => m.Id == account.MemberId && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound();
        }

        var gymInfo = await _dbContext.Gyms
            .AsNoTracking()
            .Where(g => g.Id == account.TenantId)
            .Select(g => new
            {
                g.Name,
                g.Code,
                LogoHash = _dbContext.GymLogos
                    .Where(l => l.GymId == g.Id)
                    .Select(l => l.ContentHash)
                    .SingleOrDefault()
            })
            .SingleOrDefaultAsync(cancellationToken);

        var gymName = gymInfo?.Name ?? string.Empty;
        var gymLogoUrl = GymLogoRules.PublicUrl(gymInfo?.Code, gymInfo?.LogoHash);

        var subscription = member.Subscriptions
            .OrderByDescending(s => s.EndDate)
            .ThenByDescending(s => s.CreatedAt)
            .FirstOrDefault();

        var today = _gymClock.Today;

        if (subscription is null)
        {
            return Ok(new ClientSummaryDto(
                member.Id, member.FullName, member.Email, gymName,
                null, null, null, 0,
                MemberStatus.Pending.ToString(),
                _membershipStatusService.GetTailwindClass(MemberStatus.Pending),
                gymLogoUrl));
        }

        var status = _membershipStatusService.GetStatus(subscription.EndDate, today, subscription.Status);

        return Ok(new ClientSummaryDto(
            member.Id,
            member.FullName,
            member.Email,
            gymName,
            subscription.Plan?.Name,
            subscription.StartDate,
            subscription.EndDate,
            _membershipStatusService.GetDaysToExpire(subscription.EndDate, today),
            status.ToString(),
            _membershipStatusService.GetTailwindClass(status),
            gymLogoUrl));
    }

    /// <summary>
    /// La rutina del socio: solo las que cubren el dia de hoy, que es lo que se le puede pedir que
    /// haga. El historial no se le devuelve — no lo necesita para entrenar y es una lista que solo
    /// crece.
    /// <para>
    /// El socio sale del token, igual que en <c>summary</c>, asi que no hay id que cambiar en la URL
    /// para leer la rutina de otro. Encima Routines tiene filtro por tenant.
    /// </para>
    /// <para>
    /// Puede devolver mas de una y es correcto: un plan semanal y el "hoy toca pierna" del entrenador
    /// conviven, y elegir una en silencio esconderia trabajo asignado.
    /// </para>
    /// </summary>
    [HttpGet("routines")]
    public async Task<ActionResult<IReadOnlyList<RoutineDto>>> Routines(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return Unauthorized();
        }

        var memberId = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => u.MemberId)
            .SingleOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        var routines = await _routines.ListAsync(
            memberId, trainerId: null, includeInactive: false, onlyCurrent: true, since: null, cancellationToken);

        return Ok(routines);
    }

    /// <summary>
    /// El historial de ejercicios del socio: las rutinas que le asignaron en una ventana hacia atras,
    /// para que pueda ver que ha entrenado y filtrarlo por grupo muscular.
    /// <para>
    /// 🔴 Es el historial de lo <b>asignado</b>, no de lo <b>cumplido</b>. No existe ninguna entidad
    /// que registre que el socio completo una serie (lo marcado vive en el navegador), asi que el
    /// servidor no puede afirmar que esto se hizo — solo que se le mando. Cuando exista esa tabla,
    /// este mismo endpoint puede devolver ademas lo cumplido sin que la pantalla cambie de forma.
    /// </para>
    /// <para>
    /// Con ventana y no completo: el comentario de <see cref="Routines"/> ya advertia que el
    /// historial "es una lista que solo crece", y eso sigue siendo cierto. Ver
    /// <see cref="RoutineRules.HistoryDefaultDays"/>.
    /// </para>
    /// </summary>
    [HttpGet("routines/history")]
    public async Task<ActionResult<IReadOnlyList<RoutineDto>>> RoutineHistory(
        [FromQuery] int? days,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return Unauthorized();
        }

        var memberId = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => u.MemberId)
            .SingleOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        // Se recorta en lugar de rechazar: un parametro fuera de rango en una pantalla de consulta no
        // merece un 400 que deje al socio sin historial, y el tope es lo que protege la consulta.
        var window = Math.Clamp(days ?? RoutineRules.HistoryDefaultDays, 1, RoutineRules.HistoryMaxDays);
        var since = _gymClock.Today.AddDays(-window);

        var routines = await _routines.ListAsync(
            memberId, trainerId: null, includeInactive: false, onlyCurrent: false, since, cancellationToken);

        return Ok(routines);
    }

    /// <summary>
    /// Lo que viene: las rutinas con algun dia entre manana y <see cref="RoutineRules.UpcomingDays"/>
    /// dias, para la tarjeta "Proximo entrenamiento" (y el "hoy es dia de descanso") de la app.
    /// <para>
    /// Aparte de <see cref="Routines"/> a proposito: aquel es lo que se entrena hoy, y la pantalla trata
    /// un ejercicio sin fecha como "de todos los dias". Mezclar aqui las de manana las volveria
    /// marcables hoy. Es solo lectura: guardar series de un dia que no es hoy se rechaza
    /// (<see cref="IsDueOn"/>).
    /// </para>
    /// </summary>
    [HttpGet("routines/upcoming")]
    public async Task<ActionResult<IReadOnlyList<RoutineDto>>> UpcomingRoutines(CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        var today = _gymClock.Today;
        var until = today.AddDays(RoutineRules.UpcomingDays);

        // `since` filtra por EndDate >= hoy; los dias concretos se miran aqui, que son pocos por socio.
        var routines = await _routines.ListAsync(
            memberId, trainerId: null, includeInactive: false, onlyCurrent: false, since: today, cancellationToken);

        return Ok(routines.Where(r => r.Days.Any(day => day > today && day <= until)).ToList());
    }

    /// <summary>
    /// El plan de alimentacion del socio para hoy. Mismas reglas que <see cref="Routines"/>: el socio
    /// sale del token, solo lo vigente, y puede haber mas de uno.
    /// </summary>
    [HttpGet("meal-plans")]
    public async Task<ActionResult<IReadOnlyList<MealPlanDto>>> MealPlans(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return Unauthorized();
        }

        var memberId = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => u.MemberId)
            .SingleOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        var plans = await _mealPlans.ListAsync(
            memberId, trainerId: null, includeInactive: false, onlyCurrent: true, cancellationToken);

        return Ok(plans);
    }

    /// <summary>
    /// Lo que el socio lleva hecho hoy: por que serie va en cada ejercicio y desde cuando entrena.
    /// <para>
    /// Es lo que permite que la sesion deje de vivir en un solo telefono. Antes esto se leia de
    /// <c>localStorage</c>, asi que abrir la app en otro dispositivo empezaba de cero y el entrenador
    /// no veia nada; ahora la fuente es la tabla y el navegador es solo cache.
    /// </para>
    /// </summary>
    [HttpGet("workout")]
    public async Task<ActionResult<WorkoutSessionDto>> Workout(CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        return Ok(await SessionAsync(memberId.Value, _gymClock.Today, cancellationToken));
    }

    /// <summary>
    /// Guardar el estado completo de un ejercicio hoy: que series hizo y con que peso y repeticiones cada
    /// una, mas el esfuerzo percibido y si sintio dolor. Es lo que usa la pantalla del socio desde que
    /// apunta el peso serie a serie (40 kg en la primera, 45 en la segunda).
    /// <para>
    /// Reconcilia contra lo que manda, igual que <see cref="MarkWorkoutSets"/>: las series que no vienen
    /// se borran, las que ya estaban se corrigen sin perder su hora y las nuevas se crean. Repetir la
    /// peticion no cambia nada. Mismas reglas de propiedad: solo un ejercicio de una rutina activa suya.
    /// </para>
    /// </summary>
    [HttpPut("workout/{routineExerciseId:guid}/sets")]
    public async Task<ActionResult<WorkoutSessionDto>> SaveWorkoutSets(
        Guid routineExerciseId,
        [FromBody] SaveWorkoutSetsRequest request,
        CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        var prescription = await _dbContext.RoutineExercises
            .AsNoTracking()
            .Where(x => x.Id == routineExerciseId)
            .Select(x => new
            {
                x.Sets,
                OwnerId = x.Routine!.MemberId,
                RoutineActive = x.Routine.IsActive,
                RoutineDays = x.Routine.Days,
                ExerciseDate = x.Date
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (prescription is null || prescription.OwnerId != memberId || !prescription.RoutineActive)
        {
            return NotFound();
        }

        // Solo se marca lo de hoy. La app le muestra al socio su proximo entrenamiento, y sin esto un
        // ejercicio de manana se podia guardar hoy (con fecha de hoy), mezclando dos dias en su registro.
        if (!IsDueOn(prescription.RoutineDays, prescription.ExerciseDate, _gymClock.Today))
        {
            return BadRequest("Este ejercicio no te toca hoy: podras marcarlo el dia que corresponde.");
        }

        var entries = request.Sets ?? Array.Empty<WorkoutSetEntryRequest>();

        if (entries.Select(e => e.SetNumber).Distinct().Count() != entries.Count)
        {
            return BadRequest("Cada serie puede venir una sola vez.");
        }

        foreach (var entry in entries)
        {
            if (entry.SetNumber < 1 || entry.SetNumber > prescription.Sets)
            {
                return BadRequest($"La serie debe estar entre 1 y {prescription.Sets}.");
            }

            if (entry.WeightKg is < 0 or > WorkoutRules.MaxWeightKg)
            {
                return BadRequest($"El peso debe estar entre 0 y {WorkoutRules.MaxWeightKg} kg.");
            }

            if (entry.Reps is < 0 or > WorkoutRules.MaxReps)
            {
                return BadRequest($"Las repeticiones deben estar entre 0 y {WorkoutRules.MaxReps}.");
            }
        }

        if (request.Rpe is int rpe && (rpe < WorkoutRules.MinRpe || rpe > WorkoutRules.MaxRpe))
        {
            return BadRequest($"El esfuerzo debe estar entre {WorkoutRules.MinRpe} y {WorkoutRules.MaxRpe}.");
        }

        var today = _gymClock.Today;

        var existing = await _dbContext.WorkoutSets
            .Where(x => x.MemberId == memberId
                && x.RoutineExerciseId == routineExerciseId
                && x.Date == today)
            .ToListAsync(cancellationToken);

        // El esfuerzo y el dolor son del ejercicio: si esta peticion no los trae, se conservan los que ya
        // tenia, y van a todas sus series para que leerlos de cualquiera de el mismo resultado.
        var effort = request.Rpe ?? existing.Select(x => x.Rpe).FirstOrDefault(value => value.HasValue);
        var pain = request.Pain ?? existing.Any(x => x.Pain);

        var wanted = entries.ToDictionary(e => e.SetNumber);
        var removed = existing.Where(x => !wanted.ContainsKey(x.SetNumber)).ToList();
        if (removed.Count > 0)
        {
            _dbContext.WorkoutSets.RemoveRange(removed);
        }

        var kept = existing.Where(x => wanted.ContainsKey(x.SetNumber)).ToDictionary(x => x.SetNumber);
        foreach (var entry in entries)
        {
            if (!kept.TryGetValue(entry.SetNumber, out var row))
            {
                row = new WorkoutSet
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantProvider.CurrentTenantId,
                    MemberId = memberId.Value,
                    RoutineExerciseId = routineExerciseId,
                    Date = today,
                    SetNumber = entry.SetNumber,
                    CompletedAt = DateTimeOffset.UtcNow
                };
                _dbContext.WorkoutSets.Add(row);
            }

            // Corregir el peso de una serie ya hecha no cambia cuando se hizo: el cronometro sale de ahi.
            row.WeightKg = entry.WeightKg;
            row.Reps = entry.Reps;
            row.Rpe = effort;
            row.Pain = pain;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(await SessionAsync(memberId.Value, today, cancellationToken));
    }

    /// <summary>
    /// Marcar por que serie va el socio en un ejercicio de su rutina.
    /// <para>
    /// Recibe el total, no un incremento — ver <see cref="MarkWorkoutSetsRequest"/> —  asi que reconcilia:
    /// crea las series que falten y borra las que sobren. Mandar 0 deshace el ejercicio entero. Repetir
    /// la misma peticion no cambia nada, que es lo que hace segura una pantalla que se toca con una mano
    /// entre serie y serie y con la wifi del gimnasio.
    /// </para>
    /// <para>
    /// 🔴 <b>No se comprueba que el ejercicio toque hoy</b>, solo que sea suyo. Es deliberado: el dia ya
    /// es el del gimnasio (<see cref="IGymClock"/>), pero un socio que entrena pasada la medianoche
    /// sigue con la rutina de ayer en pantalla, y rechazarle el marcado ahi le romperia el
    /// entrenamiento a cambio de nada: registrar una serie de un ejercicio que se le asigno no es un
    /// abuso, es como mucho un dia corrido.
    /// </para>
    /// </summary>
    [HttpPut("workout/{routineExerciseId:guid}")]
    public async Task<ActionResult<WorkoutSessionDto>> MarkWorkoutSets(
        Guid routineExerciseId,
        [FromBody] MarkWorkoutSetsRequest request,
        CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        // La prescripcion, comprobando de paso que cuelga de una rutina de ESTE socio. El filtro por
        // tenant ya impide leer la de otro gimnasio, pero no la de un compañero del mismo: sin esta
        // comprobacion, un id copiado de otro socio se registraria como propio.
        var prescription = await _dbContext.RoutineExercises
            .AsNoTracking()
            .Where(x => x.Id == routineExerciseId)
            .Select(x => new
            {
                x.Sets,
                OwnerId = x.Routine!.MemberId,
                RoutineActive = x.Routine.IsActive,
                RoutineDays = x.Routine.Days,
                ExerciseDate = x.Date
            })
            .SingleOrDefaultAsync(cancellationToken);

        // 404 y no 403 cuando es de otro: distinguirlos confirmaria que ese id existe.
        if (prescription is null || prescription.OwnerId != memberId || !prescription.RoutineActive)
        {
            return NotFound();
        }

        // Solo se marca lo de hoy. La app le muestra al socio su proximo entrenamiento, y sin esto un
        // ejercicio de manana se podia guardar hoy (con fecha de hoy), mezclando dos dias en su registro.
        if (!IsDueOn(prescription.RoutineDays, prescription.ExerciseDate, _gymClock.Today))
        {
            return BadRequest("Este ejercicio no te toca hoy: podras marcarlo el dia que corresponde.");
        }

        if (request.CompletedSets < 0 || request.CompletedSets > prescription.Sets)
        {
            return BadRequest($"Las series completadas deben estar entre 0 y {prescription.Sets}.");
        }

        if (request.WeightKg is < 0 or > WorkoutRules.MaxWeightKg)
        {
            return BadRequest($"El peso debe estar entre 0 y {WorkoutRules.MaxWeightKg} kg.");
        }

        if (request.Reps is < 0 or > WorkoutRules.MaxReps)
        {
            return BadRequest($"Las repeticiones deben estar entre 0 y {WorkoutRules.MaxReps}.");
        }

        var today = _gymClock.Today;

        var existing = await _dbContext.WorkoutSets
            .Where(x => x.MemberId == memberId
                && x.RoutineExerciseId == routineExerciseId
                && x.Date == today)
            .ToListAsync(cancellationToken);

        // Las que sobran: el socio toco una serie ya marcada para corregirse ("voy por la 2, no por la 3").
        var extra = existing.Where(x => x.SetNumber > request.CompletedSets).ToList();

        if (extra.Count > 0)
        {
            _dbContext.WorkoutSets.RemoveRange(extra);
        }

        var already = existing.Select(x => x.SetNumber).ToHashSet();

        for (var number = 1; number <= request.CompletedSets; number++)
        {
            if (already.Contains(number))
            {
                continue;
            }

            _dbContext.WorkoutSets.Add(new WorkoutSet
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantProvider.CurrentTenantId,
                MemberId = memberId.Value,
                RoutineExerciseId = routineExerciseId,
                Date = today,
                SetNumber = number,
                // Solo a la ultima. Tocar la serie 3 marca tambien la 1 y la 2, y ponerles a esas el peso
                // que se acaba de mover seria inventar dos registros que nadie apunto; se quedan en null,
                // que es "no se registro" y no "cero kilos".
                WeightKg = number == request.CompletedSets ? request.WeightKg : null,
                Reps = number == request.CompletedSets ? request.Reps : null,
                CompletedAt = DateTimeOffset.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        // Se devuelve la sesion entera y no solo el ejercicio tocado para que la pantalla pueda
        // reconciliarse de una vez: si el socio marco algo en otro telefono, aparece aqui.
        return Ok(await SessionAsync(memberId.Value, today, cancellationToken));
    }

    /// <summary>
    /// Borrar el entrenamiento de hoy: el boton "Reiniciar" de la pantalla.
    /// <para>
    /// Un solo endpoint y no una llamada por ejercicio. Reiniciar con N peticiones puede fallar a la
    /// mitad y dejar la sesion medio borrada, que es un estado que el socio no pidio y no entiende.
    /// </para>
    /// <para>
    /// Borra de verdad, y solo el dia de hoy. Es lo unico que el socio puede deshacer: lo de ayer ya es
    /// historial del entrenador y no le pertenece rehacerlo.
    /// </para>
    /// </summary>
    [HttpDelete("workout")]
    public async Task<ActionResult<WorkoutSessionDto>> ResetWorkout(CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);

        if (memberId is null)
        {
            return NotFound();
        }

        var today = _gymClock.Today;

        await _dbContext.WorkoutSets
            .Where(x => x.MemberId == memberId && x.Date == today)
            .ExecuteDeleteAsync(cancellationToken);

        return Ok(await SessionAsync(memberId.Value, today, cancellationToken));
    }

    // ---- evaluacion, consentimiento y comidas ----------------------------------------------------

    /// <summary>Si el socio ya dio su consentimiento, y su ultima evaluacion (solo con consentimiento).</summary>
    [HttpGet("assessment")]
    public async Task<ActionResult<ClientAssessmentDto>> Assessment(CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        return Ok(await ClientAssessmentAsync(memberId.Value, cancellationToken));
    }

    /// <summary>
    /// El socio autoriza a su entrenador y al gimnasio a tratar sus datos de salud y habitos. Es lo
    /// primero que se le pide antes de la evaluacion: sin esto el servidor no guarda ni muestra nada de
    /// eso. Repetirlo no cambia la fecha original.
    /// </summary>
    [HttpPut("consent")]
    public async Task<ActionResult<ClientAssessmentDto>> GiveConsent(CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        var member = await _dbContext.Members.SingleAsync(m => m.Id == memberId, cancellationToken);
        member.HealthDataConsentAt ??= DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(await ClientAssessmentAsync(memberId.Value, cancellationToken));
    }

    /// <summary>
    /// El socio retira su consentimiento. El personal deja de ver su evaluacion y sus comidas en el acto;
    /// las filas se conservan por si lo vuelve a dar.
    /// </summary>
    [HttpDelete("consent")]
    public async Task<ActionResult<ClientAssessmentDto>> RevokeConsent(CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        var member = await _dbContext.Members.SingleAsync(m => m.Id == memberId, cancellationToken);
        member.HealthDataConsentAt = null;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(await ClientAssessmentAsync(memberId.Value, cancellationToken));
    }

    /// <summary>El cuestionario "Cuentanos de ti": una evaluacion nueva, llenada por el socio.</summary>
    [HttpPost("assessment")]
    public async Task<ActionResult<ClientAssessmentDto>> SaveAssessment(
        SaveAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        var member = await _dbContext.Members.AsNoTracking().SingleAsync(m => m.Id == memberId, cancellationToken);
        if (member.HealthDataConsentAt is null)
        {
            return Conflict("Primero da tu consentimiento para compartir estos datos con tu entrenador.");
        }

        var assessment = new MemberAssessment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            MemberId = member.Id,
            Source = AssessmentRules.SourceMember,
            RecordedBy = member.FullName
        };

        var error = AssessmentMapping.Apply(request, assessment);
        if (error is not null)
        {
            return BadRequest(error);
        }

        _dbContext.MemberAssessments.Add(assessment);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(await ClientAssessmentAsync(member.Id, cancellationToken));
    }

    /// <summary>Lo que el socio marco de su dieta en los ultimos dias (por defecto 30).</summary>
    [HttpGet("meals")]
    public async Task<ActionResult<MemberMealLogDto>> Meals([FromQuery] int? days, CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        var consentAt = await _dbContext.Members
            .Where(m => m.Id == memberId)
            .Select(m => m.HealthDataConsentAt)
            .SingleAsync(cancellationToken);

        var window = Math.Clamp(days ?? 30, 1, AssessmentRules.MealLogMaxDays);
        var since = _gymClock.Today.AddDays(-(window - 1));
        var logs = consentAt is null
            ? new List<MealLogDto>()
            : (await _dbContext.MealLogs
                .AsNoTracking()
                .Where(l => l.MemberId == memberId && l.Date >= since)
                .OrderByDescending(l => l.Date)
                .ToListAsync(cancellationToken))
                .Select(AssessmentMapping.ToDto)
                .ToList();

        return Ok(new MemberMealLogDto(consentAt, window, logs));
    }

    /// <summary>
    /// Marcar una comida de hoy: "Done" (la cumpli), "Partial" (a medias) o "Skipped" (no), con una nota
    /// opcional de lo que comio. Sin estado se desmarca. El dia lo decide el servidor.
    /// </summary>
    [HttpPut("meals/{meal}")]
    public async Task<ActionResult<MemberMealLogDto>> SaveMeal(
        string meal,
        SaveMealLogRequest request,
        CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        var mealName = AssessmentRules.Match(AssessmentRules.Meals, meal);
        if (mealName is null)
        {
            return BadRequest("La comida debe ser Breakfast, Lunch o Dinner.");
        }

        var status = AssessmentRules.Match(AssessmentRules.MealStatuses, request.Status);
        if (!string.IsNullOrWhiteSpace(request.Status) && status is null)
        {
            return BadRequest("El estado debe ser Done, Partial o Skipped.");
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is not null && note.Length > AssessmentRules.TextMaxLength)
        {
            return BadRequest($"La nota no puede superar {AssessmentRules.TextMaxLength} caracteres.");
        }

        var consentAt = await _dbContext.Members
            .Where(m => m.Id == memberId)
            .Select(m => m.HealthDataConsentAt)
            .SingleAsync(cancellationToken);
        if (consentAt is null)
        {
            return Conflict("Primero da tu consentimiento para compartir estos datos con tu entrenador.");
        }

        var today = _gymClock.Today;
        var existing = await _dbContext.MealLogs
            .SingleOrDefaultAsync(l => l.MemberId == memberId && l.Date == today && l.Meal == mealName, cancellationToken);

        if (status is null)
        {
            if (existing is not null)
            {
                _dbContext.MealLogs.Remove(existing);
            }
        }
        else if (existing is null)
        {
            _dbContext.MealLogs.Add(new MealLog
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantProvider.CurrentTenantId,
                MemberId = memberId.Value,
                Date = today,
                Meal = mealName,
                Status = status,
                Note = note
            });
        }
        else
        {
            existing.Status = status;
            existing.Note = note;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var logs = await _dbContext.MealLogs
            .AsNoTracking()
            .Where(l => l.MemberId == memberId && l.Date == today)
            .ToListAsync(cancellationToken);
        return Ok(new MemberMealLogDto(consentAt, 1, logs.Select(AssessmentMapping.ToDto).ToList()));
    }

    private async Task<ClientAssessmentDto> ClientAssessmentAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var consentAt = await _dbContext.Members
            .Where(m => m.Id == memberId)
            .Select(m => m.HealthDataConsentAt)
            .SingleAsync(cancellationToken);

        if (consentAt is null)
        {
            return new ClientAssessmentDto(null, null);
        }

        var latest = await _dbContext.MemberAssessments
            .AsNoTracking()
            .Where(a => a.MemberId == memberId)
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new ClientAssessmentDto(consentAt, latest is null ? null : AssessmentMapping.ToDto(latest));
    }

    /// <summary>
    /// Métricas y rendimiento del socio: resumen global, evolución del peso corporal y desglose
    /// de los entrenamientos día por día en la ventana solicitada.
    /// Permite al socio saber qué día entrenó, si completó o dejó incompleto cada ejercicio,
    /// y cuánto tiempo demoró en completar la sesión (expresado solo en minutos).
    /// </summary>
    [HttpGet("metrics")]
    public async Task<ActionResult<ClientMetricsResponseDto>> GetMetrics(
        [FromQuery] int? days,
        CancellationToken cancellationToken)
    {
        var memberId = await CurrentMemberIdAsync(cancellationToken);
        if (memberId is null)
        {
            return NotFound();
        }

        var windowDays = Math.Clamp(days ?? 30, 7, 90);
        var today = _gymClock.Today;
        var fromDate = today.AddDays(-(windowDays - 1));

        // 1. Datos del socio: peso actual
        var member = await _dbContext.Members
            .AsNoTracking()
            .Where(m => m.Id == memberId)
            .Select(m => new { m.WeightKg })
            .SingleOrDefaultAsync(cancellationToken);

        // 2. Historial de pesajes (ProgressRecords)
        var progressRecords = await _dbContext.ProgressRecords
            .AsNoTracking()
            .Where(p => p.MemberId == memberId && p.WeightKg.HasValue)
            .OrderBy(p => p.Date)
            .Select(p => new WeightHistoryPointDto(p.Date, p.WeightKg!.Value))
            .ToListAsync(cancellationToken);

        decimal? initialWeight = progressRecords.FirstOrDefault()?.WeightKg ?? member?.WeightKg;
        decimal? currentWeight = member?.WeightKg ?? progressRecords.LastOrDefault()?.WeightKg;

        // 3. Rutinas asignadas en la ventana (proyección explícita sin bytes de ExerciseMedia)
        var routines = await _dbContext.Routines
            .AsNoTracking()
            .Where(r => r.MemberId == memberId && r.IsActive && r.StartDate <= today && r.EndDate >= fromDate)
            .Select(r => new
            {
                r.Id,
                r.Days,
                Exercises = r.Exercises.Select(e => new
                {
                    e.Id,
                    e.ExerciseId,
                    ExerciseName = e.Exercise != null ? e.Exercise.Name : "Ejercicio",
                    PrimaryMuscleGroup = e.Exercise != null ? (MuscleGroup?)e.Exercise.PrimaryMuscleGroup : null,
                    e.Date,
                    e.Sets,
                    e.Position
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        // 4. Series realizadas en la ventana
        var workoutSets = await _dbContext.WorkoutSets
            .AsNoTracking()
            .Where(w => w.MemberId == memberId && w.Date >= fromDate && w.Date <= today)
            .ToListAsync(cancellationToken);

        var workoutSetsByDate = workoutSets
            .GroupBy(w => w.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        // 5. Construir los días a evaluar (días con rutinas asignadas O con series registradas)
        var activeDates = new HashSet<DateOnly>();
        foreach (var r in routines)
        {
            foreach (var d in r.Days)
            {
                if (d >= fromDate && d <= today)
                {
                    activeDates.Add(d);
                }
            }
        }
        foreach (var d in workoutSetsByDate.Keys)
        {
            activeDates.Add(d);
        }

        var dayMetricsList = new List<ClientDayWorkoutMetricsDto>();

        foreach (var date in activeDates.OrderByDescending(d => d))
        {
            var assignedForDay = routines
                .Where(r => r.Days.Contains(date))
                .SelectMany(r => r.Exercises.Where(e => e.Date == null || e.Date == date))
                .OrderBy(e => e.Position)
                .ToList();

            var setsForDay = workoutSetsByDate.TryGetValue(date, out var ws) ? ws : new List<WorkoutSet>();

            int? durationMinutes = null;
            if (setsForDay.Count > 0)
            {
                var minTime = setsForDay.Min(s => s.CompletedAt);
                var maxTime = setsForDay.Max(s => s.CompletedAt);
                var minutes = (int)Math.Round((maxTime - minTime).TotalMinutes);
                durationMinutes = Math.Max(1, minutes);
            }

            var setsByRoutineExercise = setsForDay
                .GroupBy(s => s.RoutineExerciseId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var exerciseMetricsList = new List<ClientDayExerciseMetricsDto>();
            var totalAssigned = 0;
            var totalCompleted = 0;

            var processedIds = new HashSet<Guid>();
            foreach (var assigned in assignedForDay)
            {
                processedIds.Add(assigned.Id);
                var doneCount = setsByRoutineExercise.TryGetValue(assigned.Id, out var doneSets) ? doneSets.Count : 0;
                decimal? maxWeight = doneSets != null && doneSets.Any(s => s.WeightKg.HasValue)
                    ? doneSets.Where(s => s.WeightKg.HasValue).Max(s => s.WeightKg)
                    : null;

                totalAssigned += assigned.Sets;
                totalCompleted += doneCount;

                string status;
                if (doneCount >= assigned.Sets && assigned.Sets > 0)
                {
                    status = "Completo";
                }
                else if (doneCount > 0)
                {
                    status = "Incompleto";
                }
                else
                {
                    status = "No realizado";
                }

                exerciseMetricsList.Add(new ClientDayExerciseMetricsDto(
                    assigned.ExerciseId,
                    assigned.ExerciseName,
                    assigned.PrimaryMuscleGroup?.ToString(),
                    assigned.Sets,
                    doneCount,
                    status,
                    maxWeight));
            }

            foreach (var kvp in setsByRoutineExercise)
            {
                if (!processedIds.Contains(kvp.Key))
                {
                    var extraSets = kvp.Value;
                    var maxWeight = extraSets.Any(s => s.WeightKg.HasValue)
                        ? extraSets.Where(s => s.WeightKg.HasValue).Max(s => s.WeightKg)
                        : null;
                    totalCompleted += extraSets.Count;

                    exerciseMetricsList.Add(new ClientDayExerciseMetricsDto(
                        Guid.Empty,
                        "Ejercicio adicional",
                        null,
                        extraSets.Count,
                        extraSets.Count,
                        "Completo",
                        maxWeight));
                }
            }

            string dayStatus;
            if (totalCompleted == 0)
            {
                dayStatus = "No realizado";
            }
            else if (totalAssigned > 0 && totalCompleted >= totalAssigned)
            {
                dayStatus = "Completo";
            }
            else
            {
                dayStatus = "Incompleto";
            }

            dayMetricsList.Add(new ClientDayWorkoutMetricsDto(
                date,
                durationMinutes,
                totalAssigned,
                totalCompleted,
                dayStatus,
                exerciseMetricsList));
        }

        // 6. Métricas globales
        var daysWithSets = dayMetricsList.Where(d => d.TotalCompletedSets > 0).ToList();
        var totalDaysTrained = daysWithSets.Count;
        var averageDurationMinutes = daysWithSets.Any(d => d.DurationMinutes.HasValue)
            ? (int)Math.Round(daysWithSets.Where(d => d.DurationMinutes.HasValue).Average(d => d.DurationMinutes!.Value))
            : 0;

        var allAssignedSets = dayMetricsList.Sum(d => d.TotalAssignedSets);
        var allCompletedSets = dayMetricsList.Sum(d => d.TotalCompletedSets);
        var adherencePercent = allAssignedSets > 0
            ? Math.Clamp((int)Math.Round(allCompletedSets * 100.0 / allAssignedSets), 0, 100)
            : (totalDaysTrained > 0 ? 100 : 0);

        return Ok(new ClientMetricsResponseDto(
            currentWeight,
            initialWeight,
            totalDaysTrained,
            averageDurationMinutes,
            adherencePercent,
            progressRecords,
            dayMetricsList));
    }

    /// <summary>
    /// Agrupa las series del dia en la forma que consume la pantalla. El inicio de la sesion es la
    /// primera serie marcada, no la primera vez que se abrio la app: el socio lee su rutina en el
    /// vestuario mucho antes de tocar una maquina, y arrancar el cronometro ahi convertiria el numero en
    /// una medida de cuanto tardo en cambiarse.
    /// </summary>
    private static WorkoutSessionDto BuildSession(
        DateOnly date,
        List<WorkoutSet> sets,
        IReadOnlyList<PreviousExerciseLogDto>? previous = null)
    {
        var exercises = sets
            .GroupBy(x => x.RoutineExerciseId)
            .Select(group =>
            {
                var ordered = group.OrderBy(x => x.SetNumber).ToList();
                var last = ordered[^1];
                return new WorkoutExerciseProgressDto(
                    group.Key,
                    ordered.Count,
                    last.WeightKg,
                    last.Reps,
                    ordered.Select(x => new WorkoutSetDto(x.SetNumber, x.WeightKg, x.Reps)).ToList(),
                    ordered.Select(x => x.Rpe).FirstOrDefault(rpe => rpe.HasValue),
                    ordered.Any(x => x.Pain));
            })
            .ToList();

        return new WorkoutSessionDto(
            date,
            sets.Count == 0 ? null : sets.Min(x => x.CompletedAt),
            sets.Count == 0 ? null : sets.Max(x => x.CompletedAt),
            exercises,
            previous ?? Array.Empty<PreviousExerciseLogDto>());
    }

    /// <summary>
    /// La sesion de hoy mas "la vez pasada" de cada ejercicio de las rutinas vigentes: las series del
    /// ultimo dia en que el socio hizo ese ejercicio, para que la pantalla le proponga el mismo peso y
    /// pueda ver si progresa. Se busca por ejercicio y no por linea de rutina, porque la rutina de este
    /// mes tiene lineas nuevas pero la sentadilla es la misma.
    /// </summary>
    private async Task<WorkoutSessionDto> SessionAsync(Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        var sets = await _dbContext.WorkoutSets
            .AsNoTracking()
            .Where(x => x.MemberId == memberId && x.Date == today)
            .ToListAsync(cancellationToken);

        var exerciseIds = await _dbContext.Routines
            .AsNoTracking()
            .Where(r => r.MemberId == memberId && r.IsActive && r.StartDate <= today && r.EndDate >= today)
            .SelectMany(r => r.Exercises.Select(e => e.ExerciseId))
            .Distinct()
            .ToListAsync(cancellationToken);

        var since = today.AddDays(-WorkoutRules.PreviousLookbackDays);
        var history = await _dbContext.WorkoutSets
            .AsNoTracking()
            .Where(w => w.MemberId == memberId
                && w.Date < today
                && w.Date >= since
                && exerciseIds.Contains(w.RoutineExercise!.ExerciseId))
            .Select(w => new { w.RoutineExercise!.ExerciseId, w.Date, w.SetNumber, w.WeightKg, w.Reps })
            .ToListAsync(cancellationToken);

        var previous = history
            .GroupBy(h => h.ExerciseId)
            .Select(group =>
            {
                var lastDay = group.Max(h => h.Date);
                var lastSets = group
                    .Where(h => h.Date == lastDay)
                    // El mismo ejercicio en dos lineas el mismo dia repetiria numeros de serie.
                    .GroupBy(h => h.SetNumber)
                    .Select(g => g.First())
                    .OrderBy(h => h.SetNumber)
                    .Select(h => new WorkoutSetDto(h.SetNumber, h.WeightKg, h.Reps))
                    .ToList();
                return new PreviousExerciseLogDto(group.Key, lastDay, lastSets);
            })
            .ToList();

        return BuildSession(today, sets, previous);
    }
}
