namespace GymSaaS.Application.Abstractions;

/// <summary>
/// El "hoy" del gimnasio: la fecha en la hora local de donde esta, no en UTC.
/// <para>
/// Antes cada controlador sacaba la fecha con <c>DateOnly.FromDateTime(DateTime.UtcNow)</c>. En
/// Colombia (UTC-5) ese dia cambia a las 19:00, que es la hora a la que mas gente entrena: el socio
/// pasaba a ver la rutina de manana, una sesion empezada a las 18:45 se partia en dos dias y una
/// membresia "vencia" cinco horas antes de tiempo. Toda fecha de calendario que dependa de "ahora"
/// sale de aqui.
/// </para>
/// <para>
/// Una sola zona para todos los gimnasios (<c>App:TimeZone</c>), porque todos estan hoy en Colombia.
/// Cuando haya uno en otra zona, esta es la unica pieza que tiene que aprender a leerla del gimnasio.
/// </para>
/// </summary>
public interface IGymClock
{
    /// <summary>La fecha de hoy en la hora local del gimnasio.</summary>
    DateOnly Today { get; }

    /// <summary>La fecha local del gimnasio en la que cae un instante.</summary>
    DateOnly DateOf(DateTimeOffset instant);

    /// <summary>
    /// La medianoche local del gimnasio de una fecha, como instante. Es el limite de un dia o de un mes
    /// para comparar con instantes guardados (<c>PaidAt</c>, <c>CreatedAt</c>), y lo que se guarda
    /// cuando alguien elige solo una fecha, sin hora. Viene con offset 0, que es lo unico que Npgsql
    /// acepta guardar.
    /// </summary>
    DateTimeOffset StartOf(DateOnly date);
}
