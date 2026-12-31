using GymSaaS.Application.Abstractions;
using GymSaaS.Infrastructure.Time;
using Microsoft.Extensions.Configuration;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// "Hoy" con el mismo calendario que el servidor (<see cref="IGymClock"/>: App:TimeZone, que en las
/// pruebas queda en su valor por defecto, America/Bogota).
/// <para>
/// Las pruebas sacaban la fecha con <c>DateTime.UtcNow</c>. Mientras el servidor tambien lo hacia
/// daba igual; ahora que el servidor usa la hora de Colombia, una rutina creada "para hoy" en UTC
/// seria de manana a partir de las 19:00 y las pruebas fallarian solo de noche.
/// </para>
/// </summary>
internal static class GymDay
{
    private static readonly IGymClock Clock = new GymClock(new ConfigurationBuilder().Build(), TimeProvider.System);

    public static DateOnly Today => Clock.Today;

    public static DateOnly DateOf(DateTimeOffset instant) => Clock.DateOf(instant);

    public static DateTimeOffset StartOf(DateOnly date) => Clock.StartOf(date);
}
