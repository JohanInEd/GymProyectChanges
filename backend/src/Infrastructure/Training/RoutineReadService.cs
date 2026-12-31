using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.Infrastructure.Training;

/// <inheritdoc />
public sealed class RoutineReadService : IRoutineReadService
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly IGymClock _gymClock;

    public RoutineReadService(GymSaaSDbContext dbContext, IGymClock gymClock)
    {
        _dbContext = dbContext;
        _gymClock = gymClock;
    }

    public async Task<IReadOnlyList<RoutineDto>> ListAsync(
        Guid? memberId,
        Guid? trainerId,
        bool includeInactive,
        bool onlyCurrent,
        DateOnly? since,
        CancellationToken cancellationToken)
    {
        var today = _gymClock.Today;
        var query = BaseQuery();

        if (!includeInactive)
        {
            query = query.Where(r => r.IsActive);
        }

        if (memberId is Guid member && member != Guid.Empty)
        {
            query = query.Where(r => r.MemberId == member);
        }

        if (trainerId is Guid trainer && trainer != Guid.Empty)
        {
            query = query.Where(r => r.TrainerId == trainer);
        }

        if (onlyCurrent)
        {
            // Hoy tiene que ser uno de los dias marcados, no bastar con caer entre el primero y el
            // ultimo: una rutina del 2, el 5 y el 10 no se entrena el 7. La comparacion con StartDate
            // y EndDate se queda delante porque es la que puede usar el indice
            // (TenantId, MemberId, EndDate); el Contains sobre el array descarta el resto.
            query = query.Where(r => r.StartDate <= today && today <= r.EndDate && r.Days.Contains(today));
        }

        if (since is DateOnly from)
        {
            // Por EndDate y no por StartDate: una rutina del mes que empezo antes de la ventana pero
            // llega hasta dentro de ella si tiene dias que el socio entreno, y filtrar por el inicio
            // la haria desaparecer entera de su historial.
            query = query.Where(r => r.EndDate >= from);
        }

        var routines = await query
            .OrderByDescending(r => r.StartDate)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        return await ToDtosAsync(routines, today, cancellationToken);
    }

    public async Task<RoutineDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var routine = await BaseQuery().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (routine is null)
        {
            return null;
        }

        var today = _gymClock.Today;
        var dtos = await ToDtosAsync(new List<Routine> { routine }, today, cancellationToken);
        return dtos[0];
    }

    /// <summary>
    /// 🔴 Incluye el ejercicio de cada linea y sus maquinas —  la pantalla del socio necesita el
    /// nombre, la zona y el estado (HU-13/HU-14) — pero <b>nunca</b> <c>Exercise.Media</c>. Esa
    /// coleccion trae los bytes de cada archivo, que es exactamente lo que la tabla aparte existe para
    /// evitar; el hash con el que se arma la URL de la imagen se pide por separado, igual que en
    /// ExercisesController.BaseQuery.
    /// </summary>
    private IQueryable<Routine> BaseQuery() => _dbContext.Routines
        .AsNoTracking()
        .Include(r => r.Member)
        .Include(r => r.Exercises)
            .ThenInclude(e => e.Exercise)
                .ThenInclude(e => e!.AlternativeExercise)
        .Include(r => r.Exercises)
            .ThenInclude(e => e.Exercise)
                .ThenInclude(e => e!.Machines)
                    .ThenInclude(m => m.Machine);

    private async Task<List<RoutineDto>> ToDtosAsync(
        List<Routine> routines,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var trainerIds = routines
            .Where(r => r.TrainerId.HasValue)
            .Select(r => r.TrainerId!.Value)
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

        var exerciseIds = routines
            .SelectMany(r => r.Exercises)
            .Select(e => e.ExerciseId)
            .Distinct()
            .ToList();

        // Los dos tipos en una sola consulta y no una por tipo: son la misma tabla y el mismo filtro,
        // y el indice unico (ExerciseId, Kind) garantiza como mucho una fila de cada, asi que repartir
        // el resultado en dos diccionarios no puede chocar.
        var media = exerciseIds.Count == 0
            ? new List<MediaRef>()
            : await _dbContext.ExerciseMedia
                .AsNoTracking()
                .Where(m => exerciseIds.Contains(m.ExerciseId))
                // 🔴 La proyeccion es la que mantiene los bytes fuera: sin ella EF materializa la
                // entidad entera y esta consulta barre todos los ejercicios de todas las rutinas.
                .Select(m => new MediaRef(m.ExerciseId, m.Kind, m.ContentHash))
                .ToListAsync(cancellationToken);

        var images = media
            .Where(m => m.Kind == ExerciseMediaKind.Image)
            .ToDictionary(m => m.ExerciseId, m => m.ContentHash);

        var animations = media
            .Where(m => m.Kind == ExerciseMediaKind.Animation)
            .ToDictionary(m => m.ExerciseId, m => m.ContentHash);

        return routines.Select(routine => ToDto(routine, today, trainers, images, animations)).ToList();
    }

    private sealed record MediaRef(Guid ExerciseId, ExerciseMediaKind Kind, string ContentHash);

    private static RoutineDto ToDto(
        Routine routine,
        DateOnly today,
        IReadOnlyDictionary<Guid, string> trainers,
        IReadOnlyDictionary<Guid, string> images,
        IReadOnlyDictionary<Guid, string> animations) => new(
        routine.Id,
        routine.MemberId,
        routine.Member?.FullName ?? string.Empty,
        routine.TrainerId,
        routine.TrainerId is Guid trainerId && trainers.TryGetValue(trainerId, out var name) ? name : null,
        routine.Name,
        routine.Scope.ToString(),
        routine.StartDate,
        routine.EndDate,
        routine.Days,
        routine.Notes,
        routine.CreatedBy,
        routine.IsActive,
        routine.IsActive && routine.Days.Contains(today),
        routine.CreatedAt,
        routine.Exercises
            .OrderBy(item => item.Position)
            .Select(item => ToDto(item, images, animations))
            .ToList());

    private static RoutineExerciseDto ToDto(
        RoutineExercise item,
        IReadOnlyDictionary<Guid, string> images,
        IReadOnlyDictionary<Guid, string> animations)
    {
        var exercise = item.Exercise;
        var machines = (exercise?.Machines ?? new List<ExerciseMachine>())
            .Where(m => m.Machine is not null)
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.Machine!.Name)
            .Select(m => new ExerciseMachineDto(
                m.MachineId,
                m.Machine!.Name,
                m.Machine.InternalCode,
                m.Machine.Zone,
                m.Machine.Status,
                MachineRules.IsUsable(m.Machine.Status) && m.Machine.IsActive,
                m.IsPrimary))
            .ToList();

        return new RoutineExerciseDto(
            item.Id,
            item.ExerciseId,
            exercise?.Name ?? "Ejercicio",
            exercise?.PrimaryMuscleGroup.ToString() ?? string.Empty,
            exercise is null
                ? Array.Empty<string>()
                : MuscleRules.ResolvePrimary(exercise.PrimaryMuscleGroup, exercise.PrimaryMuscles)
                    .Select(m => m.ToString())
                    .ToList(),
            exercise is null
                ? Array.Empty<string>()
                : MuscleRules.Parse(exercise.SecondaryMuscles).Select(m => m.ToString()).ToList(),
            exercise?.Type.ToString() ?? string.Empty,
            item.Date,
            item.Sets,
            item.Reps,
            item.RestSeconds,
            item.Notes,
            item.Position,
            MediaUrl(item.ExerciseId, images, ExerciseMediaKind.Image),
            MediaUrl(item.ExerciseId, animations, ExerciseMediaKind.Animation),
            exercise?.IsActive ?? false,
            // Un ejercicio sin maquinas siempre se puede hacer; con maquinas, basta una operativa.
            machines.Count == 0 || machines.Any(m => m.Available),
            exercise?.AlternativeExercise?.Name,
            machines,
            item.TargetWeightKg,
            exercise?.EquipmentCategory.ToString(),
            exercise?.Contraindications ?? (IReadOnlyList<string>)Array.Empty<string>(),
            exercise?.IsModifiable ?? false);
    }

    /// <summary>
    /// La misma URL que arma <c>ExercisesController</c>, y tiene que seguir siendolo: el hash en la
    /// consulta es lo que permite cachear el archivo un ano sin arriesgarse a servir el anterior, y
    /// dos formas distintas de nombrar el mismo archivo lo descargarian dos veces.
    /// </summary>
    private static string? MediaUrl(
        Guid exerciseId,
        IReadOnlyDictionary<Guid, string> hashes,
        ExerciseMediaKind kind) =>
        hashes.TryGetValue(exerciseId, out var hash)
            ? $"/api/exercises/{exerciseId}/media/{kind.ToString().ToLowerInvariant()}?v={hash}"
            : null;
}
