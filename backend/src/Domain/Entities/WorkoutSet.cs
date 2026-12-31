using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// Una serie que el socio marco como hecha (especificacion 4.6: el registro de entrenamiento).
/// <para>
/// Es la tabla que le faltaba al proyecto para poder afirmar algo. Hasta ahora
/// <see cref="RoutineExercise"/> guardaba <b>lo que el entrenador mando</b> y nada mas, y lo que el
/// socio marcaba vivia en el <c>localStorage</c> de su telefono: el entrenador no lo veia, cambiar de
/// telefono empezaba de cero y borrar los datos del navegador lo borraba. La adherencia —la pregunta
/// por la que un gimnasio paga— era literalmente incontestable.
/// </para>
/// <para>
/// <b>Una fila por serie y no un contador.</b> Un contador ("lleva 3 de 4") ocupa menos y bastaria
/// para el anillo de progreso, pero el peso y las repeticiones son de cada serie —  la primera a 80 kg
/// y la tercera a 70 cuando ya no puede mas—  y en una sola fila no caben sin inventarse una lista. El
/// contador se saca con un COUNT; de un contador no se sacan las series.
/// </para>
/// </summary>
public sealed class WorkoutSet : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    /// <summary>
    /// El socio, aunque se podria llegar a el por <see cref="RoutineExercise"/> -&gt;
    /// <see cref="Routine"/>. Se repite aqui por dos razones: es la columna con la que se pregunta
    /// "?que hizo este socio en estos dias?" (el indice de adherencia, sin tocar dos tablas mas), y
    /// hace que comprobar que una serie es de quien dice ser sea una comparacion y no un join.
    /// </summary>
    public Guid MemberId { get; set; }

    public Guid RoutineExerciseId { get; set; }

    /// <summary>
    /// El dia de entrenamiento al que cuenta la serie.
    /// <para>
    /// Hace falta aunque <see cref="RoutineExercise.Date"/> exista, porque ese es nullable y null
    /// significa "todos los dias de la rutina": un circuito que se repite lunes, miercoles y viernes
    /// es <b>un</b> RoutineExercise, y sin esta columna las series del lunes y las del viernes serian
    /// indistinguibles.
    /// </para>
    /// <para>
    /// Lo decide el servidor en UTC, nunca la peticion. Es la fecha con la que se juzga si el socio
    /// cumplio, asi que dejarsela al cliente permitiria rellenar a mano una semana entera que no se
    /// entreno. Es ademas el mismo "hoy" que usa <c>RoutineReadService</c> para decidir que rutina
    /// esta vigente, asi que lo que se marca y lo que se ve son siempre del mismo dia.
    /// </para>
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>Que numero de serie es, empezando en 1. Nunca pasa de las que mando el entrenador.</summary>
    public int SetNumber { get; set; }

    /// <summary>
    /// El peso que movio, si lo apunto. Nullable a proposito y no 0: hay ejercicios sin peso (dominadas,
    /// plancha, caminadora) y sobre todo el socio puede limitarse a marcar la serie, que es lo que hace
    /// hoy la pantalla. Un 0 diria "levanto cero kilos", que es una afirmacion distinta de "no lo apunto"
    /// y ensuciaria cualquier grafica de progresion.
    /// </summary>
    public decimal? WeightKg { get; set; }

    /// <summary>
    /// Las repeticiones que hizo de verdad. Aqui si es un entero, al reves que
    /// <see cref="RoutineExercise.Reps"/>, que es texto: "8-10" y "al fallo" son prescripciones validas,
    /// pero lo que ocurrio fue un numero concreto. Nullable por lo mismo que el peso.
    /// </summary>
    public int? Reps { get; set; }

    /// <summary>
    /// El instante exacto. De el sale el cronometro de la sesion (el minimo del dia es cuando empezo a
    /// entrenar de verdad, no cuando abrio la app en el vestuario) y con el se puede saber cuanto duro.
    /// </summary>
    public DateTimeOffset CompletedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Que tan duro se sintio el ejercicio ese dia, del 1 al 10 (esfuerzo percibido). Es del ejercicio y
    /// no de la serie —  el socio lo dice una vez al terminar —, asi que se repite en todas las series del
    /// ejercicio ese dia; leerlo de cualquiera de ellas da lo mismo.
    /// </summary>
    public int? Rpe { get; set; }

    /// <summary>Si el socio aviso dolor o molestia en este ejercicio ese dia. Mismo criterio que <see cref="Rpe"/>.</summary>
    public bool Pain { get; set; }

    public RoutineExercise? RoutineExercise { get; set; }
    public Member? Member { get; set; }
}
