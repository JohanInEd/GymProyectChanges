using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Common;

/// <summary>
/// Las reglas de una rutina en un solo lugar: de que fecha a que fecha vale cada alcance y hasta
/// donde llegan las series, las repeticiones y el descanso.
/// <para>
/// El periodo se calcula aqui y no en el formulario a proposito. La fecha de fin es lo que decide si
/// el socio ve la rutina hoy, asi que si la mandara el cliente, un navegador con la fecha mal puesta
/// (o un curl) podria dejar una rutina "de hoy" vigente un ano.
/// </para>
/// </summary>
public static class RoutineRules
{
    /// <summary>
    /// Tope de ejercicios por rutina. No es una regla del negocio, es un limite de tamano: sin el,
    /// una peticion puede pedir que se escriban decenas de miles de filas de una sola vez.
    /// </summary>
    public const int MaxExercises = 40;

    public const int MaxSets = 20;
    public const int MaxRestSeconds = 900;

    /// <summary>
    /// Cuanto historial se le devuelve al socio de una vez, y el tope que puede pedir.
    /// <para>
    /// Existe un tope porque el historial es "una lista que solo crece": sin ventana, la pantalla de
    /// un socio de dos anos acabaria descargando todas sus rutinas con sus ejercicios y sus maquinas
    /// cada vez que la abre. Noventa dias cubren de sobra la pregunta que se hace de verdad
    /// ("¿hace cuanto no entreno pierna?") y el tope de un ano evita que un parametro en la URL
    /// convierta la consulta en un volcado de la tabla.
    /// </para>
    /// </summary>
    public const int HistoryDefaultDays = 90;

    public const int HistoryMaxDays = 365;

    /// <summary>
    /// Hasta cuantos dias por delante ve el socio su proximo entrenamiento (<c>/api/me/routines/upcoming</c>).
    /// Una semana: lo que hace falta para organizarse, sin que el plan del mes entero llegue a su telefono
    /// antes de tiempo.
    /// </summary>
    public const int UpcomingDays = 7;
    public const int RepsMaxLength = 40;
    public const int NameMaxLength = 120;
    public const int NotesMaxLength = 500;

    // Los topes y la normalizacion de los dias marcados estan en TrainingDayRules: son los mismos para
    // una rutina y para un plan de alimentacion.

    /// <summary>
    /// De que dia a que dia vale la rutina. El mes es un mes de calendario y no 30 dias fijos: una
    /// rutina asignada el 31 de enero termina en febrero, no el 2 de marzo.
    /// </summary>
    public static (DateOnly Start, DateOnly End) Period(RoutineScope scope, DateOnly start) => scope switch
    {
        RoutineScope.Dia => (start, start),
        RoutineScope.Semana => (start, start.AddDays(6)),
        RoutineScope.Mes => (start, EndOfMonthPeriod(start)),
        _ => (start, start)
    };

    /// <summary>
    /// El ultimo dia de un periodo de un mes. Normalmente es el dia anterior al mismo dia del mes que
    /// viene (del 3 de agosto al 2 de septiembre).
    /// <para>
    /// El caso que obliga a que esto sea una funcion y no una linea: <c>AddMonths</c> <b>recorta</b>
    /// cuando el dia no existe en el mes destino, asi que el 31 de enero mas un mes es el 28 de
    /// febrero. Restarle un dia daria el 27 y dejaria al socio sin rutina justo el ultimo dia del mes.
    /// Cuando hubo recorte, el periodo termina en esa fecha recortada. Lo encontro una prueba, no una
    /// revision.
    /// </para>
    /// </summary>
    private static DateOnly EndOfMonthPeriod(DateOnly start)
    {
        var anniversary = start.AddMonths(1);
        return anniversary.Day == start.Day ? anniversary.AddDays(-1) : anniversary;
    }

    /// <summary>Etiqueta por defecto cuando el entrenador no le pone nombre a la rutina.</summary>
    public static string DefaultName(RoutineScope scope) => scope switch
    {
        RoutineScope.Dia => "Rutina del dia",
        RoutineScope.Semana => "Rutina de la semana",
        RoutineScope.Mes => "Rutina del mes",
        _ => "Rutina"
    };

    /// <summary>
    /// El alcance que describe una lista de dias ya marcados: un solo dia, algo que cabe en una semana
    /// natural, o mas. Se deriva en vez de creerle al cliente porque los botones "Hoy / Una semana / Un
    /// mes" de la pantalla solo premarcan dias, y despues el entrenador quita y pone los que quiere: la
    /// etiqueta tiene que describir lo que quedo marcado, no el boton que se pulso al principio.
    /// </summary>
    public static RoutineScope ScopeOf(IReadOnlyList<DateOnly> days)
    {
        if (days.Count == 0)
        {
            return RoutineScope.Dia;
        }

        return TrainingDayRules.Span(days) switch
        {
            <= 1 => RoutineScope.Dia,
            <= 7 => RoutineScope.Semana,
            _ => RoutineScope.Mes
        };
    }
}
