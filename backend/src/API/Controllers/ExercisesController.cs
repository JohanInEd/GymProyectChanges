using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace GymSaaS.API.Controllers;

/// <summary>
/// La biblioteca de ejercicios del gimnasio (modulo 4 de la especificacion).
/// <para>
/// Los permisos siguen la matriz 2.2, que aqui no coincide con "personal si / personal no": el
/// entrenador crea y edita pero no borra, el socio solo lee, y recepcion no escribe. De ahi las tres
/// politicas distintas sobre las acciones de este mismo controlador.
/// </para>
/// <para>
/// Crear y editar llegan como <c>multipart/form-data</c> para que la imagen pueda viajar con la
/// ficha. La imagen es <b>opcional</b>: un gimnasio puede dar de alta ejercicios sin foto y subirla
/// despues con el endpoint <c>{id}/media</c>, que tambien sirve para reemplazarla o para la
/// animacion. Un ejercicio sin foto se muestra marcado como "Sin foto" y ya se puede usar en una
/// rutina, igual que los que entran desde el catalogo sugerido.
/// </para>
/// </summary>
[ApiController]
[Route("api/exercises")]
public sealed class ExercisesController : ControllerBase
{
    /// <summary>
    /// Tope duro de la peticion completa. Los limites reales por archivo estan en
    /// <see cref="ExerciseMediaRules"/>; esto solo evita que el servidor lea en memoria un cuerpo de
    /// cientos de megabytes antes de poder rechazarlo.
    /// </summary>
    private const long MaxRequestBytes = 8L * 1024 * 1024;

    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IExerciseMediaStore _mediaStore;

    public ExercisesController(
        GymSaaSDbContext dbContext,
        ITenantProvider tenantProvider,
        IExerciseMediaStore mediaStore)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _mediaStore = mediaStore;
    }

    /// <summary>
    /// El buscador de HU-09: filtros por grupo muscular, nivel, tipo y maquina.
    /// <para>
    /// Por defecto solo devuelve los activos. Un ejercicio borrado (logicamente) sale del buscador
    /// pero sigue existiendo, porque 9.2 exige que las rutinas que ya lo usan lo sigan mostrando.
    /// </para>
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "TrainingRead")]
    public async Task<ActionResult<IReadOnlyList<ExerciseDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] string? muscleGroup,
        [FromQuery] string? level,
        [FromQuery] string? type,
        [FromQuery] Guid? machineId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query = BaseQuery();

        if (!includeInactive)
        {
            query = query.Where(e => e.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var needle = search.Trim().ToLower();
            query = query.Where(e => e.Name.ToLower().Contains(needle));
        }

        if (TryParseEnum<MuscleGroup>(muscleGroup, out var group))
        {
            query = query.Where(e => e.PrimaryMuscleGroup == group);
        }

        if (TryParseEnum<TrainingLevel>(level, out var minimumLevel))
        {
            query = query.Where(e => e.MinimumLevel == minimumLevel);
        }

        if (TryParseEnum<ExerciseType>(type, out var exerciseType))
        {
            query = query.Where(e => e.Type == exerciseType);
        }

        if (machineId is Guid machine && machine != Guid.Empty)
        {
            query = query.Where(e => e.Machines.Any(m => m.MachineId == machine));
        }

        var exercises = await query
            .OrderBy(e => e.PrimaryMuscleGroup)
            .ThenBy(e => e.Name)
            .ToListAsync(cancellationToken);

        return Ok(await ToDtosAsync(exercises, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "TrainingRead")]
    public async Task<ActionResult<ExerciseDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var exercise = await BaseQuery().SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        return exercise is null ? NotFound() : Ok(await ToDtoAsync(exercise, cancellationToken));
    }

    /// <summary>
    /// Sirve la imagen o la animacion. El socio tambien entra aqui: es la ficha del ejercicio de su
    /// rutina.
    /// <para>
    /// Esta autenticado, no anonimo. Un <c>&lt;img src&gt;</c> no manda cabecera Authorization, asi
    /// que el frontend lo pide con fetch y lo convierte en un object URL; abrirlo sin token habria
    /// sido mas comodo pero deja adivinable por GUID que ejercicios tiene cada gimnasio, y habria
    /// que defenderlo en AnonymousEndpointTests. El hash del contenido va en la consulta, asi que la
    /// respuesta se puede cachear para siempre y aun asi cambia cuando cambia el archivo.
    /// </para>
    /// </summary>
    [HttpGet("{id:guid}/media/{kind}")]
    [Authorize(Policy = "TrainingRead")]
    public async Task<IActionResult> GetMedia(Guid id, string kind, CancellationToken cancellationToken)
    {
        if (!TryParseEnum<ExerciseMediaKind>(kind, out var mediaKind))
        {
            return NotFound();
        }

        var file = await _mediaStore.OpenAsync(id, mediaKind, cancellationToken);
        if (file is null)
        {
            return NotFound();
        }

        // El ETag es el hash del contenido, asi que un navegador que ya lo tiene recibe 304 y no los
        // bytes. Sin esto cada visita a la pantalla volveria a bajar la biblioteca completa.
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(
            file.Bytes,
            file.ContentType,
            lastModified: null,
            entityTag: new EntityTagHeaderValue($"\"{file.ContentHash}\""));
    }

    [HttpPost]
    [Authorize(Policy = "TrainingAuthor")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ExerciseDto>> Create(
        [FromForm] SaveExerciseForm form,
        IFormFile? image,
        IFormFile? animation,
        CancellationToken cancellationToken)
    {
        // La imagen es opcional al crear: el gimnasio puede dar de alta muchos ejercicios rapido y
        // subir la foto despues ({id}/media o editando la ficha). Un ejercicio sin imagen se muestra
        // marcado como "Sin foto" y ya se puede asignar en una rutina, exactamente como los que
        // entran desde el catalogo sugerido. Esto relaja HU-10 a proposito (ver CONTEXT.md): el
        // respaldo sigue vivo — ExerciseMedia pinta un marco "Sin imagen", nunca un icono roto.
        var parsed = ParseForm(form);
        if (parsed.Error is not null)
        {
            return BadRequest(parsed.Error);
        }

        var duplicate = await _dbContext.Exercises
            .AsNoTracking()
            .AnyAsync(e => e.Name.ToLower() == parsed.Name.ToLower(), cancellationToken);

        if (duplicate)
        {
            // Conflict y no un upsert por nombre. Ese patron ya destruyo datos una vez en este
            // proyecto (ver el arreglo del SKU duplicado en inventario): sobrescribir en silencio un
            // ejercicio existente perderia su imagen, sus maquinas y sus instrucciones.
            return Conflict($"Ya existe un ejercicio llamado \"{parsed.Name}\".");
        }

        var alternativeError = await ValidateAlternativeAsync(parsed.AlternativeExerciseId, null, cancellationToken);
        if (alternativeError is not null)
        {
            return BadRequest(alternativeError);
        }

        var machines = await ResolveMachinesAsync(parsed.MachineIds, cancellationToken);
        if (machines.Error is not null)
        {
            return BadRequest(machines.Error);
        }

        var exercise = new Exercise
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            Name = parsed.Name
        };

        Apply(exercise, parsed);
        _dbContext.Exercises.Add(exercise);
        SyncMachines(exercise, machines.Ids);

        var mediaError = await StageMediaAsync(exercise, image, animation);
        if (mediaError is not null)
        {
            return BadRequest(mediaError);
        }

        // Un solo SaveChanges: el ejercicio, sus maquinas y su imagen existen todos o ninguno.
        await _dbContext.SaveChangesAsync(cancellationToken);

        var saved = await BaseQuery().SingleAsync(e => e.Id == exercise.Id, cancellationToken);
        return Ok(await ToDtoAsync(saved, cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "TrainingAuthor")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ExerciseDto>> Update(
        Guid id,
        [FromForm] SaveExerciseForm form,
        IFormFile? image,
        IFormFile? animation,
        CancellationToken cancellationToken)
    {
        // Aqui si se incluye Media, y eso trae los bytes. Es a proposito y esta acotado: es un solo
        // ejercicio (5 MB como maximo entre imagen y animacion) y el reemplazo necesita la fila
        // anterior cargada para borrarla en el mismo SaveChanges. La peticion que llega ya trae un
        // archivo de ese mismo orden. Lo que nunca puede hacerlo es el listado, ver BaseQuery.
        var exercise = await _dbContext.Exercises
            .Include(e => e.Machines)
            .Include(e => e.Media)
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (exercise is null)
        {
            return NotFound();
        }

        var parsed = ParseForm(form);
        if (parsed.Error is not null)
        {
            return BadRequest(parsed.Error);
        }

        var duplicate = await _dbContext.Exercises
            .AsNoTracking()
            .AnyAsync(e => e.Id != id && e.Name.ToLower() == parsed.Name.ToLower(), cancellationToken);

        if (duplicate)
        {
            return Conflict($"Ya existe un ejercicio llamado \"{parsed.Name}\".");
        }

        var alternativeError = await ValidateAlternativeAsync(parsed.AlternativeExerciseId, id, cancellationToken);
        if (alternativeError is not null)
        {
            return BadRequest(alternativeError);
        }

        var machines = await ResolveMachinesAsync(parsed.MachineIds, cancellationToken);
        if (machines.Error is not null)
        {
            return BadRequest(machines.Error);
        }

        Apply(exercise, parsed);
        exercise.UpdatedAt = DateTimeOffset.UtcNow;
        SyncMachines(exercise, machines.Ids);

        var mediaError = await StageMediaAsync(exercise, image, animation);
        if (mediaError is not null)
        {
            return BadRequest(mediaError);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var saved = await BaseQuery().SingleAsync(e => e.Id == id, cancellationToken);
        return Ok(await ToDtoAsync(saved, cancellationToken));
    }

    /// <summary>
    /// El endpoint <c>/ejercicios/{id}/multimedia</c> de la especificacion: reemplaza la imagen o
    /// sube la animacion sin volver a enviar el resto de la ficha.
    /// </summary>
    [HttpPost("{id:guid}/media")]
    [Authorize(Policy = "TrainingAuthor")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ExerciseDto>> UploadMedia(
        Guid id,
        IFormFile? image,
        IFormFile? animation,
        CancellationToken cancellationToken)
    {
        if (image is null && animation is null)
        {
            return BadRequest("No llego ningun archivo.");
        }

        var exercise = await _dbContext.Exercises
            .Include(e => e.Media)
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (exercise is null)
        {
            return NotFound();
        }

        var mediaError = await StageMediaAsync(exercise, image, animation);
        if (mediaError is not null)
        {
            return BadRequest(mediaError);
        }

        exercise.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var saved = await BaseQuery().SingleAsync(e => e.Id == id, cancellationToken);
        return Ok(await ToDtoAsync(saved, cancellationToken));
    }

    /// <summary>
    /// Borrado logico, y solo para admin: la matriz 2.2 le da al entrenador C L E sobre los
    /// ejercicios del gimnasio, sin la X.
    /// <para>
    /// El ejercicio pasa a inactivo y sale del buscador, pero la fila se queda, porque 9.2 exige que
    /// las rutinas que ya lo usan lo sigan mostrando.
    /// </para>
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "GymAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var exercise = await _dbContext.Exercises.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (exercise is null)
        {
            return NotFound();
        }

        exercise.IsActive = false;
        exercise.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// El catalogo sugerido: fichas ya escritas de los ejercicios que existen en cualquier gimnasio,
    /// para que una biblioteca nueva no empiece en cero (ver <see cref="ExercisePresets"/>).
    /// <para>
    /// Cada ficha viene marcada con si el gimnasio ya la tiene y con si la maquina que sugiere esta en
    /// su inventario, para que la pantalla pueda decir que va a pasar antes de importar nada.
    /// </para>
    /// </summary>
    [HttpGet("presets")]
    [Authorize(Policy = "TrainingRead")]
    public async Task<ActionResult<IReadOnlyList<ExercisePresetDto>>> GetPresets(CancellationToken cancellationToken)
    {
        var existing = await ExistingNamesAsync(cancellationToken);
        var existingKeys = await ExistingCatalogKeysAsync(cancellationToken);
        var machines = await MachineNamesAsync(cancellationToken);

        return Ok(ExercisePresets.All
            .Select(preset => new ExercisePresetDto(
                preset.Key,
                preset.Name,
                preset.PrimaryMuscleGroup.ToString(),
                preset.SecondaryMuscleGroups.Select(group => group.ToString()).ToList(),
                preset.Type.ToString(),
                preset.MovementPattern.ToString(),
                preset.MinimumLevel.ToString(),
                preset.IsCompound,
                preset.Instructions,
                preset.CommonMistakes,
                preset.Contraindications,
                preset.SuggestedMachine,
                existingKeys.Contains(preset.Key) || existing.Contains(preset.Name),
                preset.SuggestedMachine is not null && machines.ContainsKey(preset.SuggestedMachine),
                preset.IsModifiable && preset.Contraindications.Count > 0))
            .ToList());
    }

    /// <summary>
    /// Copia las fichas pedidas del catalogo a la biblioteca de este gimnasio.
    /// <para>
    /// Lo que ya existe con ese nombre se <b>omite</b>, no se sobreescribe. Es la misma decision que el
    /// 409 de crear un ejercicio repetido, y por el mismo motivo: sobrescribir en silencio se llevaria
    /// por delante la imagen, las maquinas y las instrucciones que ese gimnasio ya escribio. Importar
    /// dos veces por error no rompe nada.
    /// </para>
    /// <para>
    /// 🔴 Estos ejercicios entran <b>sin imagen</b>, y crear uno a mano la exige. No es un descuido: no
    /// hay ninguna foto honesta que traer en un catalogo generico, y la alternativa — meter la misma
    /// imagen de relleno en todos — es precisamente lo que HU-10 prohibe. Quedan marcados en la
    /// biblioteca hasta que alguien suba la foto del gimnasio.
    /// </para>
    /// </summary>
    [HttpPost("presets/import")]
    [Authorize(Policy = "TrainingAuthor")]
    public async Task<ActionResult<ImportExercisePresetsResponse>> ImportPresets(
        ImportExercisePresetsRequest request,
        CancellationToken cancellationToken)
    {
        var presets = ExercisePresets.Pick(request.Keys);
        if (presets.Count == 0)
        {
            return BadRequest("Selecciona al menos un ejercicio del catalogo.");
        }

        var existing = await ExistingNamesAsync(cancellationToken);
        var existingKeys = await ExistingCatalogKeysAsync(cancellationToken);
        var machines = await MachineNamesAsync(cancellationToken);
        var tenantId = _tenantProvider.CurrentTenantId;

        var created = new List<Exercise>();
        var skipped = new List<string>();
        var machinesLinked = 0;

        foreach (var preset in presets)
        {
            // Ya la tiene si la copia sigue ligada a la ficha aunque el gimnasio la haya renombrado, o si
            // otro ejercicio ocupa el nombre.
            if (existingKeys.Contains(preset.Key) || existing.Contains(preset.Name))
            {
                skipped.Add(preset.Name);
                continue;
            }

            // Se agrega al conjunto para que dos claves del catalogo con el mismo nombre no crearan dos
            // filas que el indice unico rechazaria al guardar.
            existing.Add(preset.Name);

            existingKeys.Add(preset.Key);

            // Queda ligada a la ficha (CatalogKey + huella), asi que recibe las correcciones del catalogo
            // mientras el gimnasio no la edite. Ver ExerciseCatalogSync.
            var exercise = ExerciseCatalogSync.CreateFrom(preset, tenantId);

            _dbContext.Exercises.Add(exercise);
            created.Add(exercise);

            // La maquina solo se asocia si el gimnasio ya la tiene registrada con ese nombre. Nunca se
            // crea: el inventario es lo que hay en la sala, y un catalogo generico no puede saberlo.
            if (preset.SuggestedMachine is not null && machines.TryGetValue(preset.SuggestedMachine, out var machineId))
            {
                _dbContext.Add(new ExerciseMachine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ExerciseId = exercise.Id,
                    MachineId = machineId,
                    IsPrimary = true
                });

                machinesLinked++;
            }
        }

        // El alternativo que sugiere cada ficha, si ese ejercicio ya esta en la biblioteca o entra en
        // esta misma importacion. Mismo criterio que el sembrador (ExerciseLibrarySeeder), y como alli,
        // en un segundo guardado dentro de una transaccion: dos fichas importadas juntas pueden
        // sugerirse una a la otra, y EF no inserta en una tanda dos filas nuevas que se apuntan.
        await using var transaction = created.Count > 0
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (created.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        if (created.Count > 0 && presets.Any(preset => preset.AlternativeKey is not null))
        {
            // Ya guardadas, asi que las recien importadas vienen en la consulta.
            var idsByKey = await _dbContext.Exercises
                .AsNoTracking()
                .Where(e => e.CatalogKey != null && e.IsActive)
                .Select(e => new { Key = e.CatalogKey!, e.Id })
                .ToDictionaryAsync(e => e.Key, e => e.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var exercise in created)
            {
                var alternativeKey = presets.First(preset => preset.Key == exercise.CatalogKey).AlternativeKey;
                if (alternativeKey is not null && idsByKey.TryGetValue(alternativeKey, out var alternativeId))
                {
                    exercise.AlternativeExerciseId = alternativeId;
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var ids = created.Select(exercise => exercise.Id).ToList();
        var saved = ids.Count == 0
            ? new List<Exercise>()
            : await BaseQuery().Where(e => ids.Contains(e.Id)).OrderBy(e => e.Name).ToListAsync(cancellationToken);

        return Ok(new ImportExercisePresetsResponse(
            created.Count,
            skipped.Count,
            machinesLinked,
            skipped,
            await ToDtosAsync(saved, cancellationToken)));
    }

    /// <summary>Los nombres que ya estan en la biblioteca, para comparar sin distinguir mayusculas.</summary>
    private async Task<HashSet<string>> ExistingNamesAsync(CancellationToken cancellationToken)
    {
        // includeInactive de hecho: un ejercicio borrado logicamente sigue ocupando el nombre, porque el
        // indice unico es sobre la fila y no sobre las activas. Importarlo otra vez fallaria al guardar.
        var names = await _dbContext.Exercises
            .AsNoTracking()
            .Select(e => e.Name)
            .ToListAsync(cancellationToken);

        return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Las claves del catalogo que ya tienen copia en la biblioteca, borradas incluidas.</summary>
    private async Task<HashSet<string>> ExistingCatalogKeysAsync(CancellationToken cancellationToken)
    {
        var keys = await _dbContext.Exercises
            .AsNoTracking()
            .Where(e => e.CatalogKey != null)
            .Select(e => e.CatalogKey!)
            .ToListAsync(cancellationToken);

        return new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Las maquinas vigentes del gimnasio por nombre. Si dos se llaman igual gana la primera por
    /// nombre: son la misma maquina para cualquiera que lea la pantalla.
    /// </summary>
    private async Task<Dictionary<string, Guid>> MachineNamesAsync(CancellationToken cancellationToken)
    {
        var machines = await _dbContext.Equipment
            .AsNoTracking()
            .Where(e => e.IsActive)
            .OrderBy(e => e.Name)
            .Select(e => new { e.Id, e.Name })
            .ToListAsync(cancellationToken);

        var byName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var machine in machines)
        {
            byName.TryAdd(machine.Name, machine.Id);
        }

        return byName;
    }

    /// <summary>Los vocabularios cerrados, para que el formulario no los repita a mano.</summary>
    [HttpGet("options")]
    [Authorize(Policy = "TrainingRead")]
    public ActionResult<object> GetOptions() => Ok(new
    {
        muscleGroups = Enum.GetNames<MuscleGroup>(),
        types = Enum.GetNames<ExerciseType>(),
        movementPatterns = Enum.GetNames<MovementPattern>(),
        levels = Enum.GetNames<TrainingLevel>(),
        contraindications = ContraindicationRules.Zones,
        imageMaxBytes = ExerciseMediaRules.ImageMaxBytes,
        animationMaxBytes = ExerciseMediaRules.AnimationMaxBytes,
        animationMaxSeconds = ExerciseMediaRules.AnimationMaxSeconds,
        imageContentTypes = ExerciseMediaRules.ImageContentTypes,
        animationContentTypes = ExerciseMediaRules.AnimationContentTypes
    });

    // ---- helpers ---------------------------------------------------------------------------------

    /// <summary>
    /// 🔴 Deliberadamente <b>sin</b> <c>Include(e =&gt; e.Media)</c>. Incluir esa coleccion trae los
    /// bytes, que es exactamente lo que la tabla aparte existe para evitar: un listado de 60
    /// ejercicios pasaria de unos kilobytes a cientos de megabytes. Los metadatos que la respuesta
    /// necesita (el hash, para armar la URL) se piden por separado en <see cref="LoadMediaAsync"/>.
    /// </summary>
    private IQueryable<Exercise> BaseQuery() => _dbContext.Exercises
        .AsNoTracking()
        .Include(e => e.AlternativeExercise)
        .Include(e => e.Machines)
            .ThenInclude(m => m.Machine);

    /// <summary>Que archivos tiene cada ejercicio, y con que hash. Sin los bytes.</summary>
    private async Task<Dictionary<Guid, List<MediaRef>>> LoadMediaAsync(
        IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken cancellationToken)
    {
        if (exerciseIds.Count == 0)
        {
            return new Dictionary<Guid, List<MediaRef>>();
        }

        var media = await _dbContext.ExerciseMedia
            .AsNoTracking()
            .Where(m => exerciseIds.Contains(m.ExerciseId))
            .Select(m => new MediaRef(m.ExerciseId, m.Kind, m.ContentHash))
            .ToListAsync(cancellationToken);

        return media
            .GroupBy(m => m.ExerciseId)
            .ToDictionary(group => group.Key, group => group.ToList());
    }

    private async Task<List<ExerciseDto>> ToDtosAsync(
        List<Exercise> exercises,
        CancellationToken cancellationToken)
    {
        var media = await LoadMediaAsync(exercises.Select(e => e.Id).ToList(), cancellationToken);
        return exercises
            .Select(e => ToDto(e, media.TryGetValue(e.Id, out var refs) ? refs : EmptyMedia))
            .ToList();
    }

    private async Task<ExerciseDto> ToDtoAsync(Exercise exercise, CancellationToken cancellationToken)
    {
        var media = await LoadMediaAsync(new[] { exercise.Id }, cancellationToken);
        return ToDto(exercise, media.TryGetValue(exercise.Id, out var refs) ? refs : EmptyMedia);
    }

    private sealed record MediaRef(Guid ExerciseId, ExerciseMediaKind Kind, string ContentHash);

    private static readonly List<MediaRef> EmptyMedia = new();

    private static bool TryParseEnum<TEnum>(string? raw, out TEnum value) where TEnum : struct, Enum
    {
        value = default;
        return !string.IsNullOrWhiteSpace(raw)
            // El false final impide que llegue el valor numerico del enum: "0" no debe colarse como
            // el primer miembro, igual que en StaffController con Role.Client.
            && Enum.TryParse(raw.Trim(), ignoreCase: true, out value)
            && Enum.IsDefined(value)
            && !char.IsDigit(raw.Trim()[0]);
    }

    private sealed record ParsedForm
    {
        public string? Error { get; init; }
        public string Name { get; init; } = string.Empty;
        public MuscleGroup PrimaryMuscleGroup { get; init; }
        public List<string> SecondaryMuscleGroups { get; init; } = new();
        // 🔴 Nulos a proposito, y no listas vacias: null significa "el formulario no mando este
        // campo" y vacio significa "mandalo vacio". La diferencia importa porque este formulario
        // reemplaza la ficha entera — sin ella, editar un ejercicio desde una pantalla que todavia
        // no conoce estos campos borraria sus musculos y le devolveria la categoria a Otro, en
        // silencio y con un 200. Es la misma forma del borrado que ya costo un arreglo aqui (ver el
        // SKU duplicado en inventario).
        public List<string>? PrimaryMuscles { get; init; }
        public List<string>? SecondaryMuscles { get; init; }
        public EquipmentCategory? EquipmentCategory { get; init; }
        public ExerciseType Type { get; init; }
        public MovementPattern MovementPattern { get; init; }
        public TrainingLevel MinimumLevel { get; init; }
        public bool IsCompound { get; init; }
        public string? Instructions { get; init; }
        public List<string>? InstructionSteps { get; init; }
        public string? CommonMistakes { get; init; }
        public List<string> Contraindications { get; init; } = new();
        public bool? IsModifiable { get; init; }
        public Guid? AlternativeExerciseId { get; init; }
        public List<Guid> MachineIds { get; init; } = new();
    }

    private static ParsedForm ParseForm(SaveExerciseForm form)
    {
        var name = (form.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return new ParsedForm { Error = "El nombre del ejercicio es obligatorio." };
        }

        if (name.Length > 120)
        {
            return new ParsedForm { Error = "El nombre no puede superar 120 caracteres." };
        }

        if (!TryParseEnum<MuscleGroup>(form.PrimaryMuscleGroup, out var group))
        {
            return new ParsedForm { Error = $"El grupo muscular debe ser uno de: {string.Join(", ", Enum.GetNames<MuscleGroup>())}." };
        }

        if (!TryParseEnum<ExerciseType>(form.Type, out var type))
        {
            return new ParsedForm { Error = $"El tipo debe ser uno de: {string.Join(", ", Enum.GetNames<ExerciseType>())}." };
        }

        if (!TryParseEnum<MovementPattern>(form.MovementPattern, out var pattern))
        {
            return new ParsedForm { Error = $"El patron de movimiento debe ser uno de: {string.Join(", ", Enum.GetNames<MovementPattern>())}." };
        }

        if (!TryParseEnum<TrainingLevel>(form.MinimumLevel, out var level))
        {
            return new ParsedForm { Error = $"El nivel minimo debe ser uno de: {string.Join(", ", Enum.GetNames<TrainingLevel>())}." };
        }

        var secondary = new List<string>();
        foreach (var token in Split(form.SecondaryMuscleGroups))
        {
            if (!TryParseEnum<MuscleGroup>(token, out var secondaryGroup))
            {
                return new ParsedForm { Error = $"\"{token}\" no es un grupo muscular valido." };
            }

            var value = secondaryGroup.ToString();
            if (secondaryGroup != group && !secondary.Contains(value))
            {
                secondary.Add(value);
            }
        }

        var (contraindications, contraindicationError) = ContraindicationRules.Normalize(Split(form.Contraindications));
        if (contraindicationError is not null)
        {
            return new ParsedForm { Error = contraindicationError };
        }

        // Los musculos concretos se validan pero no se exigen: una ficha que solo declara el grupo es
        // valida y el mapa cae al respaldo (MuscleRules.DefaultsFor).
        var (primaryMuscles, primaryMuscleError) = MuscleRules.Normalize(form.PrimaryMuscles);
        if (primaryMuscleError is not null)
        {
            return new ParsedForm { Error = primaryMuscleError };
        }

        var (secondaryMuscles, secondaryMuscleError) = MuscleRules.Normalize(form.SecondaryMuscles);
        if (secondaryMuscleError is not null)
        {
            return new ParsedForm { Error = secondaryMuscleError };
        }

        // Un musculo no puede ser primario y secundario a la vez: el mapa lo pintaria de dos colores
        // y ganaria el que se dibujase el ultimo, que es una decision que no deberia tomar el orden
        // de los <path> de un SVG.
        secondaryMuscles = secondaryMuscles.Where(m => !primaryMuscles.Contains(m)).ToList();

        if (!TryParseEnum<EquipmentCategory>(form.EquipmentCategory, out var equipmentCategory)
            && !string.IsNullOrWhiteSpace(form.EquipmentCategory))
        {
            return new ParsedForm { Error = $"La categoria de material debe ser una de: {string.Join(", ", Enum.GetNames<EquipmentCategory>())}." };
        }

        // Un paso por linea. Se descartan las lineas en blanco, que es lo que deja un textarea cuando
        // alguien separa los pasos con un renglon vacio. null si el campo no vino: ver ParsedForm.
        var instructionSteps = form.InstructionSteps is null
            ? null
            : form.InstructionSteps
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(step => step.Length > 500 ? step[..500] : step)
                .ToList();

        var machineIds = new List<Guid>();
        foreach (var token in Split(form.MachineIds))
        {
            if (!Guid.TryParse(token, out var machineId) || machineId == Guid.Empty)
            {
                return new ParsedForm { Error = "La lista de maquinas tiene un identificador invalido." };
            }

            if (!machineIds.Contains(machineId))
            {
                machineIds.Add(machineId);
            }
        }

        return new ParsedForm
        {
            Name = name,
            PrimaryMuscleGroup = group,
            SecondaryMuscleGroups = secondary,
            PrimaryMuscles = form.PrimaryMuscles is null ? null : primaryMuscles.ToList(),
            SecondaryMuscles = form.SecondaryMuscles is null ? null : secondaryMuscles.ToList(),
            EquipmentCategory = string.IsNullOrWhiteSpace(form.EquipmentCategory) ? null : equipmentCategory,
            Type = type,
            MovementPattern = pattern,
            MinimumLevel = level,
            IsCompound = form.IsCompound,
            Instructions = Trimmed(form.Instructions),
            InstructionSteps = instructionSteps,
            CommonMistakes = Trimmed(form.CommonMistakes),
            Contraindications = contraindications,
            IsModifiable = form.IsModifiable,
            AlternativeExerciseId = form.AlternativeExerciseId == Guid.Empty ? null : form.AlternativeExerciseId,
            MachineIds = machineIds
        };
    }

    private static void Apply(Exercise exercise, ParsedForm parsed)
    {
        exercise.Name = parsed.Name;
        exercise.PrimaryMuscleGroup = parsed.PrimaryMuscleGroup;
        exercise.SecondaryMuscleGroups = parsed.SecondaryMuscleGroups;
        // Solo si el formulario los mando. Ver el comentario en ParsedForm: no distinguir "no vino"
        // de "vino vacio" convertiria cada edicion desde una pantalla vieja en un borrado silencioso.
        if (parsed.PrimaryMuscles is not null)
        {
            exercise.PrimaryMuscles = parsed.PrimaryMuscles;
        }

        if (parsed.SecondaryMuscles is not null)
        {
            exercise.SecondaryMuscles = parsed.SecondaryMuscles;
        }

        if (parsed.EquipmentCategory is { } category)
        {
            exercise.EquipmentCategory = category;
        }
        exercise.Type = parsed.Type;
        exercise.MovementPattern = parsed.MovementPattern;
        exercise.MinimumLevel = parsed.MinimumLevel;
        exercise.IsCompound = parsed.IsCompound;
        exercise.Instructions = parsed.Instructions;

        if (parsed.InstructionSteps is not null)
        {
            exercise.InstructionSteps = parsed.InstructionSteps;
        }

        exercise.CommonMistakes = parsed.CommonMistakes;
        exercise.Contraindications = parsed.Contraindications;
        if (parsed.IsModifiable is bool mod)
        {
            exercise.IsModifiable = mod && parsed.Contraindications.Count > 0;
        }
        else if (parsed.Contraindications.Count == 0)
        {
            exercise.IsModifiable = false;
        }
        exercise.AlternativeExerciseId = parsed.AlternativeExerciseId;
        // Guardar un ejercicio inactivo lo reactiva, igual que en las maquinas: es la unica forma de
        // deshacer un borrado y ahorra un endpoint solo para eso.
        exercise.IsActive = true;
    }

    private async Task<string?> ValidateAlternativeAsync(
        Guid? alternativeId,
        Guid? selfId,
        CancellationToken cancellationToken)
    {
        if (alternativeId is not Guid alternative)
        {
            return null;
        }

        if (selfId == alternative)
        {
            return "Un ejercicio no puede ser su propia alternativa.";
        }

        // El filtro por tenant hace el trabajo: un id de otro gimnasio simplemente no existe aqui,
        // asi que no hay forma de apuntar la alternativa a la biblioteca de al lado.
        var exists = await _dbContext.Exercises
            .AsNoTracking()
            .AnyAsync(e => e.Id == alternative, cancellationToken);

        return exists ? null : "El ejercicio alternativo no existe en esta biblioteca.";
    }

    private async Task<(List<Guid> Ids, string? Error)> ResolveMachinesAsync(
        List<Guid> requested,
        CancellationToken cancellationToken)
    {
        if (requested.Count == 0)
        {
            return (requested, null);
        }

        var found = await _dbContext.Equipment
            .AsNoTracking()
            .Where(e => requested.Contains(e.Id) && e.IsActive)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var missing = requested.Except(found).ToList();
        if (missing.Count > 0)
        {
            return (requested, "Alguna de las maquinas seleccionadas no existe o esta dada de baja.");
        }

        return (requested, null);
    }

    /// <summary>
    /// Deja la asociacion con maquinas igual a la lista recibida. La primera de la lista queda como
    /// principal, que es la que la rutina mostrara primero.
    /// </summary>
    private void SyncMachines(Exercise exercise, List<Guid> machineIds)
    {
        var removed = exercise.Machines.Where(m => !machineIds.Contains(m.MachineId)).ToList();
        foreach (var link in removed)
        {
            _dbContext.Remove(link);
            exercise.Machines.Remove(link);
        }

        for (var index = 0; index < machineIds.Count; index++)
        {
            var machineId = machineIds[index];
            var link = exercise.Machines.SingleOrDefault(m => m.MachineId == machineId);
            if (link is null)
            {
                link = new ExerciseMachine
                {
                    Id = Guid.NewGuid(),
                    TenantId = exercise.TenantId,
                    ExerciseId = exercise.Id,
                    MachineId = machineId
                };
                exercise.Machines.Add(link);
                _dbContext.Add(link);
            }

            link.IsPrimary = index == 0;
        }
    }

    private async Task<string?> StageMediaAsync(Exercise exercise, IFormFile? image, IFormFile? animation)
    {
        foreach (var (file, kind) in new[]
                 {
                     (image, ExerciseMediaKind.Image),
                     (animation, ExerciseMediaKind.Animation)
                 })
        {
            if (file is null || file.Length == 0)
            {
                continue;
            }

            // Se corta por tamano antes de leer: sin esto, un archivo de 100 MB entraria completo en
            // memoria solo para acabar rechazado.
            var limit = ExerciseMediaRules.MaxBytes(kind);
            if (file.Length > limit)
            {
                var label = kind == ExerciseMediaKind.Image ? "La imagen" : "La animacion";
                var formats = string.Join(", ", ExerciseMediaRules.ContentTypes(kind));
                return $"{label} no puede superar {limit / (1024 * 1024)} MB. Formatos: {formats}";
            }

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer);
            var bytes = buffer.ToArray();

            var error = ExerciseMediaRules.Validate(kind, file.ContentType, bytes);
            if (error is not null)
            {
                return error;
            }

            _mediaStore.Stage(exercise, kind, new ExerciseMediaUpload(bytes, file.ContentType, file.FileName));
        }

        return null;
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IEnumerable<string> Split(string? raw) =>
        (raw ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static ExerciseDto ToDto(Exercise exercise, IReadOnlyList<MediaRef> media)
    {
        var machines = exercise.Machines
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

        return new ExerciseDto(
            exercise.Id,
            exercise.Name,
            exercise.PrimaryMuscleGroup.ToString(),
            exercise.SecondaryMuscleGroups,
            // Resueltos aqui y no en la pantalla: el respaldo por grupo es una regla del dominio, y
            // repetirla en cada cliente que pinte un mapa es como se acaban desincronizando.
            MuscleRules.ResolvePrimary(exercise.PrimaryMuscleGroup, exercise.PrimaryMuscles)
                .Select(m => m.ToString())
                .ToList(),
            MuscleRules.Parse(exercise.SecondaryMuscles).Select(m => m.ToString()).ToList(),
            exercise.EquipmentCategory.ToString(),
            exercise.Type.ToString(),
            exercise.MovementPattern.ToString(),
            exercise.MinimumLevel.ToString(),
            exercise.IsCompound,
            exercise.Instructions,
            exercise.InstructionSteps,
            exercise.CommonMistakes,
            exercise.Contraindications,
            exercise.AlternativeExerciseId,
            exercise.AlternativeExercise?.Name,
            exercise.IsActive,
            MediaUrl(exercise.Id, media, ExerciseMediaKind.Image),
            MediaUrl(exercise.Id, media, ExerciseMediaKind.Animation),
            machines,
            // Un ejercicio de peso corporal no tiene maquinas y siempre esta disponible; con
            // maquinas, basta una operativa para poder hacerlo.
            machines.Count == 0 || machines.Any(m => m.Available),
            exercise.IsModifiable);
    }

    private static string? MediaUrl(Guid exerciseId, IReadOnlyList<MediaRef> media, ExerciseMediaKind kind)
    {
        var file = media.FirstOrDefault(m => m.Kind == kind);
        if (file is null)
        {
            return null;
        }

        // El hash va en la consulta para que la URL cambie cuando cambie el archivo y no cuando no:
        // es lo que hace seguro cachear la respuesta durante un ano.
        var segment = kind.ToString().ToLowerInvariant();
        return $"/api/exercises/{exerciseId}/media/{segment}?v={file.ContentHash}";
    }
}
