namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Lo que el socio lleva hecho de un ejercicio en un dia: cuantas series y, desde noviembre de 2026,
/// cada una con su peso y sus repeticiones (<c>Sets</c>).
/// </summary>
public sealed record WorkoutExerciseProgressDto(
    Guid RoutineExerciseId,
    int CompletedSets,
    // El peso y las repeticiones de la ultima serie registrada, para poder proponerselos en la
    // siguiente. Van en null mientras la pantalla solo marque series sin apuntar cuanto movio.
    decimal? LastWeightKg,
    int? LastReps,
    // Cada serie marcada con su peso y sus repeticiones, en orden. El contador de arriba sigue para
    // las pantallas que solo pintan "lleva 3 de 4".
    IReadOnlyList<WorkoutSetDto>? Sets = null,
    // Esfuerzo percibido (1-10) y aviso de dolor que el socio dio para este ejercicio hoy.
    int? Rpe = null,
    bool Pain = false);

/// <summary>Una serie hecha: cual fue, con cuanto peso y cuantas repeticiones.</summary>
public sealed record WorkoutSetDto(int SetNumber, decimal? WeightKg, int? Reps);

/// <summary>
/// Lo que hizo el socio la ultima vez que entreno un ejercicio, para proponerselo hoy ("la vez
/// pasada: 40 kg x 10"). Va por ejercicio y no por linea de rutina: una rutina nueva tiene lineas
/// nuevas, pero la sentadilla es la misma.
/// </summary>
public sealed record PreviousExerciseLogDto(Guid ExerciseId, DateOnly Date, IReadOnlyList<WorkoutSetDto> Sets);

/// <summary>
/// La sesion de un dia: que lleva hecho y desde cuando.
/// <para>
/// Es la forma que ya tenia <c>workoutSession.js</c> en el navegador (una fecha, un inicio y un
/// contador por ejercicio), a proposito: asi la pantalla no cambia al dejar de leer de
/// <c>localStorage</c> y pasar a leer de aqui.
/// </para>
/// </summary>
public sealed record WorkoutSessionDto(
    DateOnly Date,
    // Cuando marco la primera serie, que es cuando empezo a entrenar de verdad. Null si aun no ha
    // marcado nada: abrir la app en el vestuario no es empezar.
    DateTimeOffset? StartedAt,
    // Cuando marco la ultima serie. Es el final de una sesion completa: la pantalla mide
    // "ultima serie - inicio" y no "ahora - inicio", que seguia creciendo cada vez que se volvia a
    // abrir la pestana de una rutina ya terminada. Null en el mismo caso que StartedAt.
    DateTimeOffset? LastSetAt,
    IReadOnlyList<WorkoutExerciseProgressDto> Exercises,
    // La ultima vez de cada ejercicio de las rutinas de hoy (ver PreviousExerciseLogDto).
    IReadOnlyList<PreviousExerciseLogDto>? Previous = null);

/// <summary>
/// Lo que manda la pantalla al marcar: <b>por cuantas series va</b>, no "suma una".
/// <para>
/// Es un estado y no un incremento a proposito. Un incremento obliga al cliente a saber cuantas
/// llevaba, y con eso dos toques rapidos, un reintento de la red o la app abierta en dos sitios suman
/// de mas. Mandando el total, la peticion se puede repetir las veces que haga falta y el resultado es
/// el mismo — que es exactamente lo que hace la pantalla al tocar la serie 3 (marca 1, 2 y 3) y al
/// tocar una ya marcada (vuelve a la anterior).
/// </para>
/// </summary>
public sealed record MarkWorkoutSetsRequest(
    int CompletedSets,
    // De la serie que se acaba de completar, si el socio los apunto. Hoy la pantalla no los pide
    // todavia; las columnas existen desde el principio porque anadirlas despues, con la tabla ya llena
    // en produccion, es bastante mas caro que dejarlas puestas.
    decimal? WeightKg,
    int? Reps);

/// <summary>
/// El estado completo de un ejercicio hoy: <b>todas</b> las series hechas, cada una con su peso y sus
/// repeticiones. Igual que <see cref="MarkWorkoutSetsRequest"/>, es un estado y no un incremento: el
/// servidor deja exactamente estas series (borra las que falten, crea o corrige las demas), asi que
/// repetir la peticion da el mismo resultado. Es lo que permite que la serie 1 vaya con 40 kg y la 2
/// con 45: antes solo se guardaba un peso por llamada, y la pantalla no lo pedia.
/// </summary>
public sealed record SaveWorkoutSetsRequest(
    IReadOnlyList<WorkoutSetEntryRequest>? Sets,
    // Del ejercicio entero, no de cada serie: el socio lo dice una vez al terminar.
    int? Rpe = null,
    bool? Pain = null);

public sealed record WorkoutSetEntryRequest(int SetNumber, decimal? WeightKg, int? Reps);
