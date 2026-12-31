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
/// Las rutinas que el entrenador asigna a sus socios (especificacion 4.4, modulos 6 y 8.2).
/// <para>
/// Todo va sobre la politica <c>TrainingAuthor</c> — propietario, administrador y entrenador — que es
/// la misma con la que se escribe la biblioteca de ejercicios: quien puede definir un ejercicio es
/// quien puede prescribirlo. Recepcion queda fuera, y el socio tambien: lo suyo lo lee desde
/// <c>GET /api/me/routines</c>, que resuelve el socio desde el token y nunca desde un id de la ruta.
/// </para>
/// <para>
/// La lectura no esta restringida al entrenador dueno de la rutina, a proposito: un gimnasio pequeno
/// cubre bajas entre entrenadores, y esconderle a un companero la rutina del socio que tiene delante no
/// protege ningun dato que su token no alcance ya. El filtro "mis clientes" es de la pantalla, y va con
/// <c>?trainerId=</c>.
/// </para>
/// <para>
/// No hay endpoint de edicion. Una rutina asignada es lo que el socio ya vio en su telefono; cambiarla
/// en sitio dejaria "lo que entreno" sin registro. Corregir es borrar (borrado logico) y asignar de
/// nuevo, que es una accion mas que la pantalla ofrece y una decision menos que tomar aqui.
/// </para>
/// </summary>
[ApiController]
[Route("api/routines")]
[Authorize(Policy = "TrainingAuthor")]
public sealed class RoutinesController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IRoutineReadService _routines;
    private readonly IAdherenceReadService _adherence;
    private readonly IGymClock _gymClock;

    public RoutinesController(
        GymSaaSDbContext dbContext,
        ITenantProvider tenantProvider,
        IRoutineReadService routines,
        IAdherenceReadService adherence,
        IGymClock gymClock)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _routines = routines;
        _adherence = adherence;
        _gymClock = gymClock;
    }

    private string CurrentUserName => User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;

    private Guid? CurrentTrainerId =>
        User.IsInRole(nameof(Role.Trainer)) && Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id
            : null;

    /// <summary>
    /// Las rutinas del gimnasio, opcionalmente de un solo socio o de un solo entrenador. Por defecto
    /// solo las no borradas; una rutina cuyo periodo ya paso sigue apareciendo, porque es el historial
    /// de lo que el socio entreno.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RoutineDto>>> GetAll(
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
                return Ok(Array.Empty<RoutineDto>());
            }
        }

        var routines = await _routines.ListAsync(
            memberId, currentTrainer ?? trainerId, includeInactive, onlyCurrent: false, since: null, cancellationToken);

        if (currentTrainer.HasValue && !memberId.HasValue)
        {
            var assignedMemberIds = await _dbContext.Members
                .Where(m => m.TrainerId == currentTrainer.Value && m.IsActive)
                .Select(m => m.Id)
                .ToListAsync(cancellationToken);

            routines = routines.Where(r => assignedMemberIds.Contains(r.MemberId)).ToList();
        }

        return Ok(routines);
    }

    /// <summary>
    /// Cuanto de lo prescrito esta cumpliendo cada socio en los ultimos dias.
    /// <para>
    /// Es la contrapartida de <c>PUT /api/me/workout</c>: el socio marca sus series y aqui es donde el
    /// gimnasio las ve. Sin esta pantalla el registro de entrenamiento existe pero es invisible para
    /// quien paga el producto.
    /// </para>
    /// <para>
    /// 🔴 <paramref name="trainerId"/> filtra por el entrenador <b>del socio</b>, mientras que el mismo
    /// parametro en <see cref="GetAll"/> filtra por el que firmo la rutina. No es un descuido: alli la
    /// pregunta es "?que rutinas escribi?" y aqui es "?como van mis socios?", y un companero que cubre
    /// una baja no deberia hacer desaparecer a un socio de la lista de su entrenador.
    /// </para>
    /// <para>
    /// La ventana se recorta en lugar de rechazarse, igual que en el historial del socio: un numero
    /// fuera de rango en una pantalla de consulta no merece un 400 que la deje vacia.
    /// </para>
    /// </summary>
    [HttpGet("adherence")]
    public async Task<ActionResult<IReadOnlyList<MemberAdherenceDto>>> Adherence(
        [FromQuery] Guid? memberId,
        [FromQuery] Guid? trainerId,
        [FromQuery] int? days,
        CancellationToken cancellationToken)
    {
        var effectiveTrainerId = CurrentTrainerId ?? trainerId;

        var adherence = await _adherence.ListAsync(
            memberId, effectiveTrainerId, days ?? 7, cancellationToken);

        return Ok(adherence);
    }

    /// <summary>
    /// El registro de entrenamiento de un socio: cada dia que entreno, cada ejercicio con lo mandado y
    /// lo hecho serie por serie (peso y repeticiones), su esfuerzo y si aviso dolor; y la progresion del
    /// peso por ejercicio. Un entrenador solo ve a sus socios asignados; a cualquier otro, 404, para no
    /// confirmar que el id existe.
    /// </summary>
    [HttpGet("log")]
    public async Task<ActionResult<MemberTrainingLogDto>> Log(
        [FromQuery] Guid memberId,
        [FromQuery] int? days,
        CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members
            .AsNoTracking()
            .Where(m => m.Id == memberId && m.IsActive)
            .Select(m => new { m.Id, m.FirstName, m.LastName, m.TrainerId })
            .SingleOrDefaultAsync(cancellationToken);

        if (member is null || (CurrentTrainerId is Guid trainerId && member.TrainerId != trainerId))
        {
            return NotFound("El socio no existe o no esta asignado a ti.");
        }

        var window = Math.Clamp(days ?? WorkoutRules.HistoryDefaultDays, 1, WorkoutRules.HistoryMaxDays);
        var since = _gymClock.Today.AddDays(-(window - 1));

        var rows = await _dbContext.WorkoutSets
            .AsNoTracking()
            .Where(w => w.MemberId == memberId && w.Date >= since)
            .Select(w => new
            {
                w.Date,
                w.RoutineExerciseId,
                w.SetNumber,
                w.WeightKg,
                w.Reps,
                w.Rpe,
                w.Pain,
                w.CompletedAt,
                ExerciseId = w.RoutineExercise!.ExerciseId,
                ExerciseName = w.RoutineExercise.Exercise != null ? w.RoutineExercise.Exercise.Name : "Ejercicio",
                PrescribedSets = w.RoutineExercise.Sets,
                PrescribedReps = w.RoutineExercise.Reps,
                w.RoutineExercise.TargetWeightKg
            })
            .ToListAsync(cancellationToken);

        var sessions = rows
            .GroupBy(r => r.Date)
            .OrderByDescending(g => g.Key)
            .Select(day => new TrainingLogDayDto(
                day.Key,
                day.Min(r => r.CompletedAt),
                day.Max(r => r.CompletedAt),
                day.GroupBy(r => r.RoutineExerciseId)
                    .OrderBy(g => g.Min(r => r.CompletedAt))
                    .Select(exercise =>
                    {
                        var first = exercise.First();
                        return new TrainingLogExerciseDto(
                            exercise.Key,
                            first.ExerciseId,
                            first.ExerciseName,
                            first.PrescribedSets,
                            first.PrescribedReps,
                            first.TargetWeightKg,
                            exercise.Select(r => r.Rpe).FirstOrDefault(rpe => rpe.HasValue),
                            exercise.Any(r => r.Pain),
                            exercise.OrderBy(r => r.SetNumber)
                                .Select(r => new WorkoutSetDto(r.SetNumber, r.WeightKg, r.Reps))
                                .ToList());
                    })
                    .ToList()))
            .ToList();

        var progression = rows
            .GroupBy(r => r.ExerciseId)
            .Select(exercise =>
            {
                var points = exercise
                    .GroupBy(r => r.Date)
                    .OrderBy(g => g.Key)
                    .Select(day => new ExerciseProgressionPointDto(
                        day.Key,
                        day.Max(r => r.WeightKg),
                        day.Sum(r => (r.WeightKg ?? 0m) * (r.Reps ?? 0))))
                    .ToList();
                var best = points.Where(p => p.MaxWeightKg.HasValue).OrderByDescending(p => p.MaxWeightKg).ThenBy(p => p.Date).FirstOrDefault();
                return new ExerciseProgressionDto(
                    exercise.Key,
                    exercise.First().ExerciseName,
                    best?.MaxWeightKg,
                    best?.Date,
                    points);
            })
            .OrderBy(p => p.ExerciseName)
            .ToList();

        return Ok(new MemberTrainingLogDto(
            member.Id,
            $"{member.FirstName} {member.LastName}".Trim(),
            window,
            sessions,
            progression));
    }

    [HttpPost]
    public async Task<ActionResult<RoutineDto>> Create(
        SaveRoutineRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.CurrentTenantId;

        // El filtro por tenant hace la isolacion: el id de un socio de otro gimnasio simplemente no
        // existe aqui, asi que sale por este 404 y no por una comprobacion aparte.
        var member = await _dbContext.Members
            .AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == request.MemberId && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound("El socio no existe en este gimnasio.");
        }

        if (CurrentTrainerId is Guid currentTrainerId && member.TrainerId != currentTrainerId)
        {
            return BadRequest("Solo puedes asignar rutinas a tus miembros asignados.");
        }

        if (!TryParseScope(request.Scope, out var scope))
        {
            return BadRequest($"El alcance debe ser uno de: {string.Join(", ", Enum.GetNames<RoutineScope>())}.");
        }

        var items = request.Exercises ?? Array.Empty<SaveRoutineExerciseRequest>();
        if (items.Count == 0)
        {
            return BadRequest("Agrega al menos un ejercicio a la rutina.");
        }

        if (items.Count > RoutineRules.MaxExercises)
        {
            return BadRequest($"Una rutina no puede tener mas de {RoutineRules.MaxExercises} ejercicios.");
        }

        // Los dias van antes que el nombre porque de ellos sale el alcance con el que se nombra la
        // rutina cuando el entrenador no le pone nombre.
        var (days, daysError) = ResolveDays(request, scope);
        if (daysError is not null)
        {
            return BadRequest(daysError);
        }

        // El alcance guardado se deduce de los dias marcados en vez de creerle al que manda la
        // peticion: los botones "Hoy / Una semana / Un mes" de la pantalla solo premarcan dias, y
        // luego el entrenador quita y pone los que quiere. La etiqueta tiene que describir lo que
        // quedo marcado. Cuando no vienen dias, esto devuelve el mismo alcance que se pidio, porque
        // los dias son exactamente el periodo de ese alcance.
        var storedScope = RoutineRules.ScopeOf(days);

        var name = Clean(request.Name) ?? RoutineRules.DefaultName(storedScope);
        if (name.Length > RoutineRules.NameMaxLength)
        {
            return BadRequest($"El nombre no puede superar {RoutineRules.NameMaxLength} caracteres.");
        }

        var trainer = await ResolveTrainerAsync(request.TrainerId, member.TrainerId, tenantId, cancellationToken);
        if (trainer.Error is not null)
        {
            return BadRequest(trainer.Error);
        }

        // Todos los ejercicios se comprueban antes de escribir ninguno: una rutina a la que le falta el
        // sexto ejercicio es peor que una rutina que no se creo.
        var requestedIds = items.Select(item => item.ExerciseId).Distinct().ToList();
        var known = await _dbContext.Exercises
            .AsNoTracking()
            .Where(e => requestedIds.Contains(e.Id) && e.IsActive)
            .Select(e => new { e.Id, e.Name, e.Contraindications, e.IsModifiable })
            .ToListAsync(cancellationToken);

        if (known.Count != requestedIds.Count)
        {
            return BadRequest("Alguno de los ejercicios seleccionados no existe en la biblioteca o esta inactivo.");
        }

        if (member.HealthDataConsentAt is not null)
        {
            var latestInjuredZones = await _dbContext.MemberAssessments
                .AsNoTracking()
                .Where(a => a.MemberId == member.Id)
                .OrderByDescending(a => a.CreatedAt)
                .Select(a => a.InjuredZones)
                .FirstOrDefaultAsync(cancellationToken);

            if (latestInjuredZones is { Count: > 0 })
            {
                var injuredSet = new HashSet<string>(latestInjuredZones, StringComparer.OrdinalIgnoreCase);
                var exercisesById = known.ToDictionary(e => e.Id);

                foreach (var item in items)
                {
                    var exercise = exercisesById[item.ExerciseId];
                    if (!exercise.IsModifiable)
                    {
                        var conflict = exercise.Contraindications.FirstOrDefault(z => injuredSet.Contains(z));
                        if (conflict is not null)
                        {
                            return BadRequest(
                                $"No se puede asignar \"{exercise.Name}\" porque afecta una zona lesionada registrada del socio ({ContraindicationRules.LabelOf(conflict)}) y el ejercicio no esta marcado como modificable.");
                        }
                    }
                }
            }
        }

        var lines = new List<RoutineExercise>(items.Count);
        for (var position = 0; position < items.Count; position++)
        {
            var parsed = ParseLine(items[position], days, position);
            if (parsed.Error is not null)
            {
                return BadRequest(parsed.Error);
            }

            lines.Add(new RoutineExercise
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ExerciseId = items[position].ExerciseId,
                Date = parsed.Date,
                Sets = parsed.Sets,
                Reps = parsed.Reps,
                RestSeconds = parsed.RestSeconds,
                TargetWeightKg = parsed.TargetWeightKg,
                Notes = parsed.Notes,
                Position = position
            });
        }

        var routine = new Routine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            MemberId = member.Id,
            TrainerId = trainer.TrainerId,
            Name = name,
            Scope = storedScope,
            // El primero y el ultimo dia marcado. La fecha de fin sigue sin venir de la peticion: se
            // deduce, igual que antes salia del alcance.
            StartDate = days[0],
            EndDate = days[^1],
            Days = days,
            Notes = Clean(request.Notes),
            CreatedBy = CurrentUserName
        };

        foreach (var line in lines)
        {
            line.RoutineId = routine.Id;
            routine.Exercises.Add(line);
        }

        _dbContext.Routines.Add(routine);

        // Un solo SaveChanges: la rutina y sus ejercicios existen todos o ninguno.
        await _dbContext.SaveChangesAsync(cancellationToken);

        var saved = await _routines.GetAsync(routine.Id, cancellationToken);
        return saved is null ? NotFound() : Ok(saved);
    }

    /// <summary>
    /// Borrado logico, como en el resto del proyecto: la rutina sale de la pantalla y del telefono del
    /// socio, pero la fila se queda, porque es el registro de que se le asigno y cuando.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var routine = await _dbContext.Routines
            .Include(r => r.Member)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (routine is null)
        {
            return NotFound();
        }

        if (CurrentTrainerId is Guid currentTrainerId && routine.Member?.TrainerId != currentTrainerId)
        {
            return Forbid();
        }

        routine.IsActive = false;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    // ---- helpers ---------------------------------------------------------------------------------

    /// <summary>
    /// Los dias de la rutina: los que marco el entrenador en el calendario, o —  si la peticion no
    /// trae ninguno —  todos los del periodo del alcance, que es como se comportaba esta API antes de
    /// que se pudieran marcar dias sueltos.
    /// </summary>
    private (List<DateOnly> Days, string? Error) ResolveDays(SaveRoutineRequest request, RoutineScope scope)
    {
        if (request.Days is not { Count: > 0 })
        {
            var start = request.StartDate ?? _gymClock.Today;
            var (periodStart, periodEnd) = RoutineRules.Period(scope, start);
            return (TrainingDayRules.EveryDay(periodStart, periodEnd), null);
        }

        var days = TrainingDayRules.Normalize(request.Days);

        if (days.Count > TrainingDayRules.MaxDays)
        {
            return (days, $"Una rutina no puede tener mas de {TrainingDayRules.MaxDays} dias marcados.");
        }

        if (TrainingDayRules.Span(days) > TrainingDayRules.MaxSpanDays)
        {
            return (days, $"Del primer al ultimo dia marcado no puede haber mas de {TrainingDayRules.MaxSpanDays} dias.");
        }

        return (days, null);
    }

    private sealed record ParsedLine
    {
        public string? Error { get; init; }
        public DateOnly? Date { get; init; }
        public int Sets { get; init; }
        public string Reps { get; init; } = string.Empty;
        public int? RestSeconds { get; init; }
        public decimal? TargetWeightKg { get; init; }
        public string? Notes { get; init; }
    }

    private static ParsedLine ParseLine(SaveRoutineExerciseRequest item, List<DateOnly> days, int position)
    {
        var label = $"El ejercicio {position + 1} de la rutina";

        var sets = item.Sets ?? 0;
        if (sets is < 1 or > RoutineRules.MaxSets)
        {
            return new ParsedLine { Error = $"{label} debe tener entre 1 y {RoutineRules.MaxSets} series." };
        }

        var reps = (item.Reps ?? string.Empty).Trim();
        if (reps.Length == 0)
        {
            return new ParsedLine { Error = $"{label} necesita las repeticiones (por ejemplo \"8-10\" o \"30 seg\")." };
        }

        if (reps.Length > RoutineRules.RepsMaxLength)
        {
            return new ParsedLine { Error = $"Las repeticiones no pueden superar {RoutineRules.RepsMaxLength} caracteres." };
        }

        if (item.RestSeconds is int rest && (rest < 0 || rest > RoutineRules.MaxRestSeconds))
        {
            return new ParsedLine { Error = $"El descanso debe estar entre 0 y {RoutineRules.MaxRestSeconds} segundos." };
        }

        if (item.TargetWeightKg is decimal target && (target < 0 || target > WorkoutRules.MaxWeightKg))
        {
            return new ParsedLine { Error = $"{label}: el peso sugerido debe estar entre 0 y {WorkoutRules.MaxWeightKg} kg." };
        }

        // El dia solo tiene sentido cuando la rutina tiene mas de uno: repartir los ejercicios de una
        // rutina de un solo dia entre varias fechas seria una rutina que el socio no puede hacer. Con
        // un solo dia se descarta en silencio en lugar de rechazarse, porque el formulario puede
        // arrastrarlo de una seleccion anterior sin que nadie lo haya pedido.
        DateOnly? date = null;
        if (days.Count > 1 && item.Date is DateOnly requested)
        {
            if (!days.Contains(requested))
            {
                return new ParsedLine
                {
                    Error = $"{label} esta puesto en el {requested:dd/MM/yyyy}, que no es uno de los dias marcados de la rutina."
                };
            }

            date = requested;
        }

        var notes = Clean(item.Notes);
        if (notes is not null && notes.Length > RoutineRules.NotesMaxLength)
        {
            return new ParsedLine { Error = $"La nota no puede superar {RoutineRules.NotesMaxLength} caracteres." };
        }

        return new ParsedLine
        {
            Date = date,
            Sets = sets,
            Reps = reps,
            RestSeconds = item.RestSeconds,
            // 0 kg no es una sugerencia, es un campo que se dejo en blanco con un cero.
            TargetWeightKg = item.TargetWeightKg is > 0 ? item.TargetWeightKg : null,
            Notes = notes
        };
    }

    /// <summary>
    /// A que entrenador se le atribuye: el que se pidio, y si no llego ninguno, el que ya tiene
    /// asignado el socio. Si quien la crea es un entrenador y no hay ni uno ni otro, la firma con su
    /// propia cuenta — es la unica lectura que no inventa un dato ni obliga a elegir de una lista donde
    /// la respuesta es obvia. El propietario o un administrador que asigna a un socio sin entrenador
    /// deja la rutina sin entrenador, que es la verdad.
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

    private static bool TryParseScope(string? raw, out RoutineScope scope)
    {
        scope = default;
        var trimmed = (raw ?? string.Empty).Trim();
        return trimmed.Length > 0
            // El numero del enum no se acepta: "0" no debe colarse como el primer miembro, igual que en
            // ExercisesController y StaffController.
            && !char.IsDigit(trimmed[0])
            && Enum.TryParse(trimmed, ignoreCase: true, out scope)
            && Enum.IsDefined(scope);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
