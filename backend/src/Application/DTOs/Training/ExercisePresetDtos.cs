namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Una ficha del catalogo sugerido, tal y como la ve la pantalla antes de importarla. No es un
/// ejercicio del gimnasio todavia: no tiene id, porque no existe ninguna fila.
/// </summary>
public sealed record ExercisePresetDto(
    string Key,
    string Name,
    string PrimaryMuscleGroup,
    IReadOnlyList<string> SecondaryMuscleGroups,
    string Type,
    string MovementPattern,
    string MinimumLevel,
    bool IsCompound,
    string Instructions,
    string CommonMistakes,
    IReadOnlyList<string> Contraindications,
    string? SuggestedMachine,
    // Este gimnasio ya tiene la ficha (ligada por la clave, aunque la haya renombrado) o un ejercicio
    // con ese nombre. La pantalla lo marca en lugar de ocultarlo:
    // saber que ya lo tienes es la mitad de la respuesta a "?que me falta?".
    bool AlreadyInLibrary,
    // La maquina sugerida existe en el inventario de este gimnasio, asi que al importar quedara
    // asociada. Cuando es falso el ejercicio entra sin maquina, y la pantalla lo dice antes de importar.
    bool MachineAvailableInGym,
    bool IsModifiable = false);

/// <summary>Las claves del catalogo que se quieren copiar a la biblioteca del gimnasio.</summary>
public sealed record ImportExercisePresetsRequest(IReadOnlyList<string>? Keys);

/// <summary>
/// El resultado de una importacion. Los nombres omitidos viajan uno a uno porque "3 omitidos" sin decir
/// cuales deja al usuario buscandolos a mano en la biblioteca.
/// </summary>
public sealed record ImportExercisePresetsResponse(
    int Imported,
    int Skipped,
    int MachinesLinked,
    IReadOnlyList<string> SkippedNames,
    IReadOnlyList<ExerciseDto> Exercises);
