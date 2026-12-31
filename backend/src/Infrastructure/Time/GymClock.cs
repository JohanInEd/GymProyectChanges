using GymSaaS.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace GymSaaS.Infrastructure.Time;

/// <summary>
/// <see cref="IGymClock"/> sobre la zona de <c>App:TimeZone</c> (por defecto <c>America/Bogota</c>).
/// <para>
/// La zona se busca con su nombre IANA, que es lo que hay en el contenedor de produccion (Debian con
/// tzdata). En Windows, con <c>InvariantGlobalization</c>, .NET no siempre traduce un nombre IANA, asi
/// que se prueba tambien el nombre de Windows. Si no aparece ninguno, el arranque falla: seguir en UTC
/// sin avisar es justo el error que esta clase existe para quitar.
/// </para>
/// </summary>
public sealed class GymClock : IGymClock
{
    public const string DefaultTimeZone = "America/Bogota";

    // Solo las que hacen falta hoy. Una zona nueva en un servidor Windows se agrega aqui; en Linux no
    // hace falta.
    private static readonly Dictionary<string, string> WindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["America/Bogota"] = "SA Pacific Standard Time",
    };

    private readonly TimeZoneInfo _zone;
    private readonly TimeProvider _time;

    public GymClock(IConfiguration configuration, TimeProvider time)
    {
        var id = configuration["App:TimeZone"];
        _zone = Resolve(string.IsNullOrWhiteSpace(id) ? DefaultTimeZone : id.Trim());
        _time = time;
    }

    public DateOnly Today => DateOf(_time.GetUtcNow());

    public DateOnly DateOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, _zone).DateTime);

    public DateTimeOffset StartOf(DateOnly date)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        // Con horario de verano una medianoche puede no existir (el reloj salta de 23:59 a 01:00); se
        // toma el primer instante del dia. Colombia no tiene horario de verano, pero App:TimeZone si
        // puede apuntar a una zona que lo tenga.
        while (_zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(30);
        }

        // El mismo instante expresado en UTC: Npgsql solo escribe DateTimeOffset con offset 0 en una
        // columna timestamptz, y con -05:00 el INSERT del pago fallaba.
        return new DateTimeOffset(midnight, _zone.GetUtcOffset(midnight)).ToUniversalTime();
    }

    private static TimeZoneInfo Resolve(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            if (WindowsNames.TryGetValue(id, out var windowsId))
            {
                return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
            }

            throw new InvalidOperationException(
                $"App:TimeZone '{id}' no es una zona horaria conocida en este servidor.", ex);
        }
    }
}
