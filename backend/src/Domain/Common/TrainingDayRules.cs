namespace GymSaaS.Domain.Common;

/// <summary>
/// Los dias marcados en un calendario, que es como se asignan tanto las rutinas como los planes de
/// alimentacion: el 2, el 5, el 10, el 20 y el 30, no "del 2 al 30".
/// <para>
/// Vive aparte de <see cref="RoutineRules"/> porque las dos cosas comparten exactamente este modelo y
/// nada mas. Un plan de alimentacion pidiendole los topes a las reglas de las rutinas se leeria como
/// una dependencia que no existe, y duplicarlos es peor: son numeros que tienen que decidirse una vez.
/// </para>
/// </summary>
public static class TrainingDayRules
{
    /// <summary>
    /// Tope de dias marcados. Un mes entrenando seis dias por semana son 26, asi que 90 deja sitio de
    /// sobra; lo que corta es que una peticion pida guardar un array de miles de fechas.
    /// </summary>
    public const int MaxDays = 90;

    /// <summary>
    /// De la primera fecha marcada a la ultima no puede haber mas de un ano. Es lo que queda de la
    /// proteccion original —  la fecha de fin no se aceptaba del cliente para que un navegador con la
    /// fecha mal puesta no dejara algo "de hoy" vigente un ano —  ahora que los dias si vienen en la
    /// peticion, porque son justamente lo que el entrenador esta eligiendo. La diferencia es que solo
    /// se ve los dias marcados, asi que una fecha absurda estorba un dia, no un ano.
    /// </summary>
    public const int MaxSpanDays = 366;

    /// <summary>
    /// Los dias marcados, sin repetidos y en orden. Se ordenan porque de aqui salen la fecha de inicio
    /// y la de fin, y porque el socio los tiene que ver en el orden en que van a ocurrir, no en el
    /// orden en que el entrenador los fue tocando en el calendario.
    /// </summary>
    public static List<DateOnly> Normalize(IEnumerable<DateOnly> days) =>
        days.Distinct().OrderBy(day => day).ToList();

    /// <summary>
    /// Todos los dias entre dos fechas, incluidas. Es lo que se guarda cuando una peticion no trae
    /// dias marcados: el periodo continuo pasa a ser sus dias, uno a uno, para que aguas abajo no haya
    /// dos modelos (un rango y una lista) sino solo la lista.
    /// </summary>
    public static List<DateOnly> EveryDay(DateOnly start, DateOnly end)
    {
        var days = new List<DateOnly>();
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            days.Add(day);
        }

        return days;
    }

    /// <summary>
    /// Cuantos dias naturales hay del primero al ultimo marcado, contando los dos. Es lo que se compara
    /// contra <see cref="MaxSpanDays"/> y lo que decide como se etiqueta el alcance.
    /// </summary>
    public static int Span(IReadOnlyList<DateOnly> days) =>
        days.Count == 0 ? 0 : days[^1].DayNumber - days[0].DayNumber + 1;
}
