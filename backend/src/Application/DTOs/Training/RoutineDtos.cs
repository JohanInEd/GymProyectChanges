namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Un ejercicio dentro de una rutina, ya resuelto para pintarse: lleva el nombre, el grupo muscular y
/// los archivos del ejercicio, y si su maquina esta disponible (HU-14), para que la pantalla no tenga
/// que cruzar la rutina con la biblioteca.
/// </summary>
public sealed record RoutineExerciseDto(
    Guid Id,
    Guid ExerciseId,
    string ExerciseName,
    string PrimaryMuscleGroup,
    // Ya resueltos con el respaldo por grupo, igual que en ExerciseDto: el socio ve el mapa del
    // ejercicio que le toca hoy sin que su pantalla tenga que saber nada de MuscleRules.
    IReadOnlyList<string> PrimaryMuscles,
    IReadOnlyList<string> SecondaryMuscles,
    string Type,
    // El dia concreto de la rutina al que toca; null = todos sus dias. Era el numero del dia de la
    // semana hasta que el calendario permitio marcar dias sueltos (ver RoutineExercise.Date).
    DateOnly? Date,
    int Sets,
    string Reps,
    int? RestSeconds,
    string? Notes,
    int Position,
    string? ImageUrl,
    // La animacion viaja junto a la imagen porque es lo unico que le ensena al socio *como* se hace el
    // ejercicio, y sin ella la pantalla de entrenamiento solo podia mostrar una foto quieta. Es la
    // misma URL firmada por hash que la imagen: null cuando el ejercicio no tiene animacion, que es el
    // caso de los 39 del catalogo importado.
    string? AnimationUrl,
    // El ejercicio sigue en la biblioteca. Falso cuando lo borraron despues de asignar la rutina: la
    // rutina lo sigue mostrando (9.2), pero la pantalla puede avisar de que ya no se ofrece.
    bool ExerciseActive,
    bool MachineAvailable,
    string? AlternativeExerciseName,
    IReadOnlyList<ExerciseMachineDto> Machines,
    // El peso sugerido por el entrenador (RoutineExercise.TargetWeightKg). Al final y con valor por
    // defecto para no mover el orden de los parametros de arriba.
    decimal? TargetWeightKg = null,
    // Con que material se hace (Exercise.EquipmentCategory, "Barra", "PesoCorporal"...). La pantalla
    // del socio lo usa para no pedir peso en una plancha y para que el primer "+" arranque en la barra
    // vacia y no en medio kilo.
    string? EquipmentCategory = null,
    IReadOnlyList<string>? Contraindications = null,
    bool IsModifiable = false);

/// <summary>Una rutina asignada, con sus ejercicios.</summary>
public sealed record RoutineDto(
    Guid Id,
    Guid MemberId,
    string MemberName,
    Guid? TrainerId,
    string? TrainerName,
    string Name,
    string Scope,
    DateOnly StartDate,
    DateOnly EndDate,
    // Los dias exactos en los que se entrena, en orden. StartDate y EndDate son el primero y el
    // ultimo, asi que entre medias puede haber dias que no son de la rutina.
    IReadOnlyList<DateOnly> Days,
    string? Notes,
    string? CreatedBy,
    bool Active,
    // Si hoy es uno de los dias de la rutina. Se calcula en el servidor porque es la unica fecha en la
    // que los dos lados estan de acuerdo: el navegador del socio puede tenerla mal puesta.
    bool CurrentToday,
    DateTimeOffset CreatedAt,
    IReadOnlyList<RoutineExerciseDto> Exercises);

public sealed record SaveRoutineExerciseRequest(
    Guid ExerciseId,
    DateOnly? Date,
    int? Sets,
    string? Reps,
    int? RestSeconds,
    string? Notes,
    // El peso con el que debe empezar, en kg. Opcional: sin el, el socio apunta el que use.
    decimal? TargetWeightKg = null);

/// <summary>
/// Lo que manda la pantalla al asignar una rutina.
/// <para>
/// <see cref="Days"/> son los dias que el entrenador marco en el calendario, y son opcionales: sin
/// ellos el servidor rellena todos los dias del periodo del alcance a partir de
/// <see cref="StartDate"/> (<c>RoutineRules.Period</c>), que es como se comportaba esta API antes de
/// que el calendario permitiera marcar dias sueltos. La fecha de fin nunca viaja — se deduce del
/// ultimo dia — para que un navegador con la fecha mal puesta no pueda alargar una rutina a voluntad.
/// </para>
/// </summary>
public sealed record SaveRoutineRequest(
    Guid MemberId,
    Guid? TrainerId,
    string? Name,
    string Scope,
    DateOnly? StartDate,
    IReadOnlyList<DateOnly>? Days,
    string? Notes,
    IReadOnlyList<SaveRoutineExerciseRequest>? Exercises);
