using GymSaaS.Infrastructure.Time;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El dia del gimnasio cambia a medianoche de Colombia y no a las 19:00, que es la medianoche UTC.
/// Sin base: la hora se fija con un <see cref="TimeProvider"/> propio, porque esperar a las siete de
/// la tarde para que la prueba falle no es una prueba.
/// </summary>
public sealed class GymClockTests
{
    [Theory]
    // 18:30 en Bogota: el mismo dia en las dos.
    [InlineData("2026-10-31T23:30:00Z", "2026-10-31")]
    // 19:30 en Bogota: en UTC ya es 1 de noviembre, en el gimnasio sigue siendo 31.
    [InlineData("2026-11-01T00:30:00Z", "2026-10-31")]
    // 23:59 en Bogota: el ultimo minuto del dia sigue siendo de ese dia.
    [InlineData("2026-11-01T04:59:00Z", "2026-10-31")]
    // 00:00 en Bogota: recien aqui cambia.
    [InlineData("2026-11-01T05:00:00Z", "2026-11-01")]
    public void Today_is_the_date_in_Bogota(string utcNow, string expected)
    {
        var clock = new GymClock(new ConfigurationBuilder().Build(), new FixedTime(DateTimeOffset.Parse(utcNow)));

        Assert.Equal(DateOnly.Parse(expected), clock.Today);
    }

    [Fact]
    public void The_start_of_a_day_is_midnight_in_Bogota()
    {
        var clock = new GymClock(new ConfigurationBuilder().Build(), TimeProvider.System);

        // Medianoche de Colombia = 05:00 UTC. La de UTC (00:00) seria las 19:00 del dia anterior.
        Assert.Equal(DateTimeOffset.Parse("2026-11-01T05:00:00Z"), clock.StartOf(new DateOnly(2026, 11, 1)));
        Assert.Equal(new DateOnly(2026, 11, 1), clock.DateOf(clock.StartOf(new DateOnly(2026, 11, 1))));
    }

    [Fact]
    public void An_unknown_time_zone_stops_the_startup()
    {
        // Seguir en UTC sin avisar es el error que el reloj existe para quitar; mejor no arrancar.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["App:TimeZone"] = "Marte/Olympus" })
            .Build();

        Assert.Throws<InvalidOperationException>(() => new GymClock(configuration, TimeProvider.System));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
