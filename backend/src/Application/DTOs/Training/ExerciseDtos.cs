namespace GymSaaS.Application.DTOs.Training;

/// <summary>La maquina tal y como la ve el socio desde un ejercicio: nombre, codigo y zona (HU-13).</summary>
public sealed record ExerciseMachineDto(
    Guid MachineId,
    string Name,
    string? InternalCode,
    string? Zone,
    string Status,
    bool Available,
    bool IsPrimary);

/// <summary>
/// Un ejercicio de la biblioteca. No lleva los bytes de la imagen: <see cref="ImageUrl"/> y
/// <see cref="AnimationUrl"/> apuntan al endpoint que los sirve, con el hash del contenido en la
/// consulta para que la respuesta se pueda cachear y aun asi cambie cuando cambia el archivo.
/// </summary>
public sealed record ExerciseDto(
    Guid Id,
    string Name,
    string PrimaryMuscleGroup,
    IReadOnlyList<string> SecondaryMuscleGroups,
    // Los musculos concretos, ya resueltos: si la ficha no declara primarios viajan los del grupo
    // (MuscleRules.ResolvePrimary), de modo que el mapa corporal nunca recibe una lista vacia y la
    // pantalla no tiene que conocer la regla del respaldo.
    IReadOnlyList<string> PrimaryMuscles,
    IReadOnlyList<string> SecondaryMuscles,
    string EquipmentCategory,
    string Type,
    string MovementPattern,
    string MinimumLevel,
    bool IsCompound,
    string? Instructions,
    IReadOnlyList<string> InstructionSteps,
    string? CommonMistakes,
    IReadOnlyList<string> Contraindications,
    Guid? AlternativeExerciseId,
    string? AlternativeExerciseName,
    bool Active,
    string? ImageUrl,
    string? AnimationUrl,
    IReadOnlyList<ExerciseMachineDto> Machines,
    // Falso cuando toda maquina asociada al ejercicio esta en mantenimiento o fuera de servicio. Es
    // el dato con el que la rutina pintara "Maquina no disponible" (HU-14). Un ejercicio sin
    // maquinas (peso corporal) siempre esta disponible.
    bool MachineAvailable,
    bool IsModifiable = false);

/// <summary>
/// Los campos de un ejercicio al crearlo o editarlo. Llegan como <c>multipart/form-data</c>, no como
/// JSON, porque la imagen es obligatoria (4.3) y la unica forma de que lo sea de verdad es que viaje
/// en la misma peticion que crea la fila.
/// </summary>
public sealed record SaveExerciseForm
{
    public string Name { get; set; } = string.Empty;
    public string PrimaryMuscleGroup { get; set; } = string.Empty;

    /// <summary>Separados por coma. Un formulario no envia arreglos, y una coma se lee mejor que name="x[0]".</summary>
    public string? SecondaryMuscleGroups { get; set; }

    /// <summary>Musculos concretos separados por coma. Opcional: sin ellos el mapa usa los del grupo.</summary>
    public string? PrimaryMuscles { get; set; }

    public string? SecondaryMuscles { get; set; }

    public string? EquipmentCategory { get; set; }

    public string Type { get; set; } = string.Empty;
    public string MovementPattern { get; set; } = string.Empty;
    public string MinimumLevel { get; set; } = string.Empty;
    public bool IsCompound { get; set; }
    public string? Instructions { get; set; }

    /// <summary>
    /// Un paso por linea, <b>no separados por coma</b> como el resto de listas de este formulario:
    /// "Baja controlando, sin despegar los talones" es un paso solo, y partirlo por comas lo
    /// convertiria en dos instrucciones a medias. Un salto de linea es ademas lo que produce sin
    /// pensarlo el textarea donde se escribe.
    /// </summary>
    public string? InstructionSteps { get; set; }

    public string? CommonMistakes { get; set; }
    public string? Contraindications { get; set; }
    public bool? IsModifiable { get; set; }
    public Guid? AlternativeExerciseId { get; set; }

    /// <summary>Ids de maquinas separados por coma. El primero de la lista queda como principal.</summary>
    public string? MachineIds { get; set; }
}
