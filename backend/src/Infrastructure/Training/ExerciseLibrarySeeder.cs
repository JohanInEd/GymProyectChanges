using GymSaaS.Application.Abstractions;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.Infrastructure.Training;

/// <summary>
/// Mantiene la biblioteca al dia con el catalogo de <see cref="ExercisePresets"/>: crea las fichas que
/// faltan y actualiza las copias que el gimnasio no edito. Es la misma copia que hace "Importar
/// catalogo" en la pantalla, pero de todo el catalogo y sin necesitar una sesion.
/// <para>
/// Recibe el <c>tenantId</c> explicito y lee siempre con <c>IgnoreQueryFilters</c> a proposito: corre
/// en el registro de un gimnasio (todavia sin tenant en el token) y en el arranque (sin
/// <c>HttpContext</c>), donde el <c>ITenantProvider</c> no resuelve nada y evaluar el filtro por tenant
/// lanzaria. Las inserciones fijan <c>TenantId</c> a mano, asi que no dependen del filtro.
/// </para>
/// </summary>
public sealed class ExerciseLibrarySeeder : IExerciseLibrarySeeder
{
    private readonly GymSaaSDbContext _dbContext;

    public ExerciseLibrarySeeder(GymSaaSDbContext dbContext) => _dbContext = dbContext;

    public async Task<int> SeedAsync(Guid tenantId, CancellationToken cancellationToken) =>
        (await SyncAsync(tenantId, ExercisePresets.All, cancellationToken)).Created;

    public async Task<ExerciseLibrarySyncResult> SyncAsync(
        Guid tenantId,
        IReadOnlyList<ExercisePreset> catalogue,
        CancellationToken cancellationToken)
    {
        // Toda la biblioteca del gimnasio, inactivos incluidos: el borrado es logico y la fila borrada
        // sigue ocupando su nombre y su clave, que es lo que impide que el catalogo la haga volver.
        // Son unas decenas o cientos de filas sin la multimedia (Media no se incluye), asi que se
        // compara en memoria. IgnoreQueryFilters + TenantId a mano porque corremos sin tenant.
        var exercises = await _dbContext.Exercises
            .IgnoreQueryFilters()
            .Where(e => e.TenantId == tenantId)
            .ToListAsync(cancellationToken);

        var byKey = new Dictionary<string, Exercise>(StringComparer.OrdinalIgnoreCase);
        foreach (var exercise in exercises.Where(e => e.CatalogKey is not null))
        {
            byKey.TryAdd(exercise.CatalogKey!, exercise);
        }

        // Los ejercicios sembrados antes de que existiera la clave solo se reconocen por el nombre, y
        // se ligan una sola vez. Que huella reciben decide si cuentan como copia sin editar:
        // - Uno que sigue siendo la ficha vieja (IsPristineCopy) recibe su propia huella, asi que
        //   cuenta como sin editar y el bucle de abajo lo pone al dia en esta misma pasada (material,
        //   musculos, patron corregido). Compararlo con la ficha de hoy no servia: la ficha cambio, la
        //   copia no, y toda copia vieja habria quedado como "personalizada".
        // - Cualquier otro (editado, o uno propio que se llama igual) recibe la huella de la ficha de
        //   hoy: solo cuenta como sin editar si su contenido ya coincide; si no, no se toca nunca.
        var linked = 0;
        foreach (var preset in catalogue)
        {
            if (byKey.ContainsKey(preset.Key))
            {
                continue;
            }

            var legacy = exercises.FirstOrDefault(e =>
                e.CatalogKey is null && string.Equals(e.Name, preset.Name, StringComparison.OrdinalIgnoreCase));

            if (legacy is null)
            {
                continue;
            }

            legacy.CatalogKey = preset.Key;
            legacy.CatalogHash = IsPristineCopy(legacy, preset)
                ? ExerciseCatalogSync.Hash(legacy)
                : ExerciseCatalogSync.Hash(preset);
            byKey[preset.Key] = legacy;
            linked++;
        }

        // La maquina solo se asocia si el gimnasio ya la registro con ese nombre, igual que la
        // importacion manual. Un gimnasio recien creado no tiene ninguna; uno que se rellena despues
        // puede tenerlas. Nunca se crea la maquina.
        var machines = await _dbContext.Equipment
            .IgnoreQueryFilters()
            .Where(e => e.TenantId == tenantId && e.IsActive)
            .Select(e => new { e.Id, e.Name })
            .ToListAsync(cancellationToken);

        var machinesByName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var machine in machines)
        {
            machinesByName.TryAdd(machine.Name, machine.Id);
        }

        // Los nombres ocupados, para no chocar con el indice unico (TenantId, Name) al crear o renombrar.
        var names = new HashSet<string>(exercises.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
        var created = 0;
        var updated = 0;
        // Las copias creadas o puestas al dia en esta pasada: las unicas a las que se les propone el
        // alternativo de la ficha.
        var refreshed = new List<(Exercise Copy, ExercisePreset Preset)>();

        foreach (var preset in catalogue)
        {
            if (byKey.TryGetValue(preset.Key, out var existing))
            {
                // Ya esta al dia, o el gimnasio la personalizo: en los dos casos no se toca.
                if (existing.CatalogHash == ExerciseCatalogSync.Hash(preset) || !ExerciseCatalogSync.IsUnmodified(existing))
                {
                    continue;
                }

                // La ficha se renombro a un nombre que el gimnasio ya usa en otro ejercicio. Se deja la
                // copia como estaba en lugar de renombrarla a medias; se reintenta en el proximo arranque.
                var renamed = !string.Equals(existing.Name, preset.Name, StringComparison.OrdinalIgnoreCase);
                if (renamed && names.Contains(preset.Name))
                {
                    continue;
                }

                names.Remove(existing.Name);
                ExerciseCatalogSync.Apply(existing, preset);
                names.Add(existing.Name);
                existing.UpdatedAt = DateTimeOffset.UtcNow;
                refreshed.Add((existing, preset));
                updated++;
                continue;
            }

            // Otro ejercicio del gimnasio ya se llama asi (uno propio, o una ficha distinta). Crear la
            // copia romperia el indice unico, asi que se omite, igual que en la importacion manual.
            if (!names.Add(preset.Name))
            {
                continue;
            }

            var copy = ExerciseCatalogSync.CreateFrom(preset, tenantId);
            _dbContext.Exercises.Add(copy);
            byKey[preset.Key] = copy;
            refreshed.Add((copy, preset));
            created++;

            if (preset.SuggestedMachine is not null
                && machinesByName.TryGetValue(preset.SuggestedMachine, out var machineId))
            {
                _dbContext.Add(new ExerciseMachine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ExerciseId = copy.Id,
                    MachineId = machineId,
                    IsPrimary = true
                });
            }
        }

        // El alternativo (HU-14: que hacer si la maquina esta en mantenimiento) es un campo del
        // gimnasio, asi que solo se rellena si la copia no tiene uno, y solo cuando la ficha se acaba
        // de copiar o de actualizar: un gimnasio que lo quito a mano no lo ve volver en cada arranque.
        // Va en un segundo SaveChanges: dos fichas pueden sugerirse una a la otra (aperturas y
        // contractor), y EF no sabe insertar en una sola tanda dos filas nuevas que se apuntan entre si.
        // La transaccion hace que las dos tandas entren juntas o ninguna.
        if (created + updated + linked == 0)
        {
            return new ExerciseLibrarySyncResult(created, updated, linked);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var alternativesLinked = false;
        foreach (var (copy, preset) in refreshed)
        {
            if (copy.AlternativeExerciseId is null
                && preset.AlternativeKey is not null
                && byKey.TryGetValue(preset.AlternativeKey, out var alternative)
                && alternative.IsActive
                && alternative.Id != copy.Id)
            {
                copy.AlternativeExerciseId = alternative.Id;
                alternativesLinked = true;
            }
        }

        if (alternativesLinked)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ExerciseLibrarySyncResult(created, updated, linked);
    }

    /// <summary>
    /// Una copia que sigue siendo la ficha tal como la sembraba la version anterior del catalogo: el
    /// mismo texto, grupo, tipo, nivel y contraindicaciones, y vacio lo que el catalogo viejo no
    /// declaraba (material y musculos detallados). El patron y los grupos secundarios no se comparan
    /// porque son justo lo que se corrigio en la ficha.
    /// <para>
    /// Se mira el contenido y no <c>UpdatedAt</c> a proposito: subir la foto de la maquina tambien
    /// mueve esa fecha, y es lo primero que hace un gimnasio, asi que casi ninguna copia real pasaba
    /// por "nunca tocada". El texto palabra por palabra es lo que la separa de un ejercicio creado a
    /// mano con el mismo nombre.
    /// </para>
    /// </summary>
    private static bool IsPristineCopy(Exercise exercise, ExercisePreset preset) =>
        string.Equals(exercise.Instructions?.Trim(), preset.Instructions.Trim(), StringComparison.Ordinal)
        && string.Equals(exercise.CommonMistakes?.Trim(), preset.CommonMistakes.Trim(), StringComparison.Ordinal)
        && exercise.PrimaryMuscleGroup == preset.PrimaryMuscleGroup
        && exercise.Type == preset.Type
        && exercise.MinimumLevel == preset.MinimumLevel
        && exercise.IsCompound == preset.IsCompound
        && exercise.Contraindications.ToHashSet().SetEquals(preset.Contraindications)
        && exercise.EquipmentCategory == EquipmentCategory.Otro
        && exercise.PrimaryMuscles.Count == 0
        && exercise.SecondaryMuscles.Count == 0;

    public async Task<int> BackfillAllGymsAsync(CancellationToken cancellationToken)
    {
        // Cada gimnasio, no solo los vacios: uno con un unico ejercicio propio tambien necesita el
        // catalogo, y uno ya al dia no cambia nada. Es lo que lleva a todos los gimnasios las fichas
        // nuevas y las corregidas en cada despliegue.
        // Gym no es tenant-scoped (es el tenant), asi que esta consulta no lleva filtro.
        var allGymIds = await _dbContext.Gyms
            .Select(g => g.Id)
            .ToListAsync(cancellationToken);

        var total = 0;
        foreach (var gymId in allGymIds)
        {
            total += await SeedAsync(gymId, cancellationToken);
        }

        return total;
    }
}
