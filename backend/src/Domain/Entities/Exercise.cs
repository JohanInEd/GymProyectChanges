using GymSaaS.Domain.Common;
using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// Un ejercicio de la biblioteca del gimnasio (especificacion 4.3).
/// <para>
/// La especificacion permite <c>gimnasio_id</c> nulo para una biblioteca global mantenida por el
/// super admin. Aqui <see cref="TenantId"/> es obligatorio y filtrado, porque este proyecto no
/// tiene el concepto de super admin: <c>User.Role</c> es siempre por gimnasio, asi que no existe
/// ningun principal que pueda escribir legitimamente en una biblioteca compartida. Cuando exista,
/// la columna se hace nullable y el filtro pasa a admitir tambien las filas sin tenant — es un
/// cambio de una linea, pero abrirlo antes seria dejar filas que nadie puede administrar.
/// </para>
/// </summary>
public sealed class Exercise : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }

    public MuscleGroup PrimaryMuscleGroup { get; set; }

    /// <summary>
    /// grupos_secundarios. La especificacion los pide en jsonb; aqui es un <c>text[]</c> de
    /// Postgres, que es el mapeo nativo de Npgsql para una lista de cadenas. Son etiquetas de un
    /// vocabulario cerrado, no un documento: un arreglo se consulta con operadores propios y no
    /// necesita que nadie acierte la forma del JSON al escribirlo.
    /// </summary>
    public List<string> SecondaryMuscleGroups { get; set; } = new();

    /// <summary>
    /// Los musculos concretos que trabaja, para el mapa corporal (<see cref="Muscle"/>). Vacio es
    /// valido y es el estado de todo lo que existe hoy: <c>MuscleRules.ResolvePrimary</c> cae
    /// entonces a los del grupo, asi que el mapa se pinta igual y detallarlo es opcional.
    /// </summary>
    public List<string> PrimaryMuscles { get; set; } = new();

    /// <summary>
    /// Los que ayudan, que el mapa pinta en un tono mas suave. Sin respaldo por grupo: si nadie los
    /// declaro, el ejercicio no tiene secundarios conocidos y adivinarlos seria inventarlos.
    /// </summary>
    public List<string> SecondaryMuscles { get; set; } = new();

    public ExerciseType Type { get; set; }
    public MovementPattern MovementPattern { get; set; }
    public TrainingLevel MinimumLevel { get; set; }

    /// <summary>
    /// Con que material se hace. Independiente de <see cref="Machines"/>, que dice que maquina de
    /// esta sala se usa: una flexion no tiene maquina y aun asi es <c>PesoCorporal</c>.
    /// </summary>
    public EquipmentCategory EquipmentCategory { get; set; } = EquipmentCategory.Otro;

    /// <summary>es_compuesto. Lo usara el generador asistido para ordenar la sesion (7.5).</summary>
    public bool IsCompound { get; set; }

    public string? Instructions { get; set; }

    /// <summary>
    /// La ejecucion partida en pasos ordenados. Se anade junto a <see cref="Instructions"/> en lugar
    /// de reemplazarlo porque las 39 fichas del catalogo ya traen su texto escrito de corrido, y
    /// trocearlo por puntos daria pasos mal cortados. La pantalla pinta la lista numerada si la hay y
    /// el parrafo si no, asi que una ficha vieja se sigue leyendo igual y una nueva se lee mejor.
    /// </summary>
    public List<string> InstructionSteps { get; set; } = new();

    public string? CommonMistakes { get; set; }

    /// <summary>contraindicaciones: zonas del cuerpo con las que este ejercicio no conviene.</summary>
    public List<string> Contraindications { get; set; } = new();

    /// <summary>
    /// True cuando el ejercicio puede adaptarse (menor peso, rango parcial o agarre neutro) a pesar de
    /// coincidir con una zona lesionada del socio, permitiendo al entrenador prescribirlo con cuidado.
    /// </summary>
    public bool IsModifiable { get; set; }

    /// <summary>
    /// ejercicio_alternativo_id. Es lo que la rutina muestra cuando la maquina esta en
    /// mantenimiento (HU-14); si no hay alternativa, el socio ve "consultar con tu entrenador"
    /// (9.2), asi que puede quedarse nulo sin romper nada.
    /// </summary>
    public Guid? AlternativeExerciseId { get; set; }

    /// <summary>
    /// La clave de la ficha del catalogo de la que se copio (<see cref="ExercisePreset.Key"/>), o nulo
    /// si el gimnasio lo creo a mano. Es la identidad del ejercicio frente al catalogo en lugar del
    /// nombre: renombrarlo, de un lado o del otro, ya no duplica la ficha.
    /// </summary>
    public string? CatalogKey { get; set; }

    /// <summary>
    /// La huella de la ficha que se le copio por ultima vez. Ver <see cref="ExerciseCatalogSync"/>:
    /// mientras lo que el ejercicio tiene coincida con ella, el gimnasio no lo edito y una version
    /// mejorada de la ficha puede reemplazarlo.
    /// </summary>
    public string? CatalogHash { get; set; }

    /// <summary>estado activo/inactivo. Borrado logico: 9.2 exige que las rutinas que ya lo usan lo sigan mostrando.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Gym? Gym { get; set; }
    public Exercise? AlternativeExercise { get; set; }
    public List<ExerciseMachine> Machines { get; set; } = new();
    public List<ExerciseMedia> Media { get; set; } = new();
}
