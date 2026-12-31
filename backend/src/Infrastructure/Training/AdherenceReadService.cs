using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.Infrastructure.Training;

/// <inheritdoc />
public sealed class AdherenceReadService : IAdherenceReadService
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly IGymClock _gymClock;

    public AdherenceReadService(GymSaaSDbContext dbContext, IGymClock gymClock)
    {
        _dbContext = dbContext;
        _gymClock = gymClock;
    }

    public async Task<IReadOnlyList<MemberAdherenceDto>> ListAsync(
        Guid? memberId,
        Guid? trainerId,
        int days,
        CancellationToken cancellationToken)
    {
        var to = _gymClock.Today;
        var window = Math.Clamp(days, 1, WorkoutRules.HistoryMaxDays);
        var from = to.AddDays(-(window - 1));

        // 🔴 Proyeccion explicita y ningun Include. La misma trampa que documenta
        // RoutineReadService: bastaria con arrastrar la navegacion a Exercise para que esta consulta
        // —  que recorre TODAS las rutinas del gimnasio en la ventana—  se trajera de paso los bytes de
        // ExerciseMedia y leyera cientos de megas de Postgres para pintar una tabla de porcentajes.
        var routinesQuery = _dbContext.Routines
            .AsNoTracking()
            .Where(r => r.IsActive && r.StartDate <= to && r.EndDate >= from);

        if (memberId is Guid onlyMember && onlyMember != Guid.Empty)
        {
            routinesQuery = routinesQuery.Where(r => r.MemberId == onlyMember);
        }

        if (trainerId is Guid trainer && trainer != Guid.Empty)
        {
            // Por el entrenador del socio y no por el de la rutina: ver IAdherenceReadService.
            routinesQuery = routinesQuery.Where(r => r.Member!.TrainerId == trainer);
        }

        var routines = await routinesQuery
            .Select(r => new
            {
                r.MemberId,
                r.Days,
                Exercises = r.Exercises.Select(e => new { e.Date, e.Sets }).ToList()
            })
            .ToListAsync(cancellationToken);

        // Lo asignado, dia a dia. Un ejercicio sin fecha vale para todos los dias de su rutina; uno con
        // fecha, solo para ese. Se cuenta por dia y no por rutina porque un socio puede tener dos
        // vigentes a la vez (el plan semanal y el "hoy toca pierna") y las dos le suman trabajo.
        var assigned = new Dictionary<Guid, (int Sets, HashSet<DateOnly> Days)>();

        foreach (var routine in routines)
        {
            if (!assigned.TryGetValue(routine.MemberId, out var entry))
            {
                entry = (0, new HashSet<DateOnly>());
            }

            foreach (var day in routine.Days)
            {
                if (day < from || day > to)
                {
                    continue;
                }

                var setsThatDay = routine.Exercises
                    .Where(e => e.Date == null || e.Date == day)
                    .Sum(e => e.Sets);

                if (setsThatDay == 0)
                {
                    continue;
                }

                entry.Sets += setsThatDay;
                entry.Days.Add(day);
            }

            assigned[routine.MemberId] = entry;
        }

        // Lo cumplido, agrupado en la base por socio y dia: de ahi salen las series, los dias que
        // entreno y el ultimo, sin traerse una fila por serie.
        var completedRows = await _dbContext.WorkoutSets
            .AsNoTracking()
            .Where(w => w.Date >= from && w.Date <= to)
            .GroupBy(w => new { w.MemberId, w.Date })
            .Select(g => new { g.Key.MemberId, g.Key.Date, Sets = g.Count() })
            .ToListAsync(cancellationToken);

        var completed = completedRows
            .GroupBy(x => x.MemberId)
            .ToDictionary(
                g => g.Key,
                g => (Sets: g.Sum(x => x.Sets), Days: g.Count(), Last: g.Max(x => x.Date)));

        var memberIds = assigned.Keys.ToList();

        var members = await _dbContext.Members
            .AsNoTracking()
            .Where(m => memberIds.Contains(m.Id))
            .Select(m => new { m.Id, m.FirstName, m.LastName, m.TrainerId })
            .ToListAsync(cancellationToken);

        var trainerIds = members
            .Where(m => m.TrainerId != null)
            .Select(m => m.TrainerId!.Value)
            .Distinct()
            .ToList();

        // Users no tiene filtro por tenant, asi que el nombre se resuelve solo para los ids que ya
        // salieron de filas del gimnasio; nunca se busca por un id que llegara de fuera.
        var trainerNames = await _dbContext.Users
            .AsNoTracking()
            .Where(u => trainerIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return members
            .Select(member =>
            {
                var work = assigned[member.Id];
                completed.TryGetValue(member.Id, out var done);

                var percent = work.Sets == 0
                    ? 0
                    : Math.Clamp((int)Math.Round(done.Sets * 100.0 / work.Sets), 0, 100);

                DateOnly? last = done.Last == default ? null : done.Last;

                return new MemberAdherenceDto(
                    member.Id,
                    $"{member.FirstName} {member.LastName}".Trim(),
                    member.TrainerId,
                    member.TrainerId is Guid id && trainerNames.TryGetValue(id, out var name) ? name : null,
                    from,
                    to,
                    work.Sets,
                    done.Sets,
                    percent,
                    work.Days.Count,
                    done.Days,
                    last,
                    last is DateOnly value ? to.DayNumber - value.DayNumber : null);
            })
            // Los peores primero: esta pantalla se abre para encontrar a quien se esta cayendo, no para
            // felicitar a quien va bien.
            .OrderBy(x => x.AdherencePercent)
            .ThenByDescending(x => x.AssignedSets)
            .ToList();
    }
}
