using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// La ficha de un activo fisico del gimnasio. Es a la vez el inventario que ya usaba la pestana
/// Operaciones y la tabla "maquinas" de la especificacion (4.3).
/// <para>
/// Se extendio esta entidad en lugar de crear una "Machine" aparte porque la misma caminadora no
/// puede tener dos estados de mantenimiento. HU-14 hace que lo que el socio ve en su rutina dependa
/// de <see cref="Status"/>, y quien sabe que una maquina se averio es recepcion, trabajando en
/// Operaciones. Con dos tablas, la etiqueta "Maquina no disponible" la decidiria la tabla que
/// alguien recordo actualizar.
/// </para>
/// </summary>
public sealed class Equipment : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public string? Category { get; set; }

    /// <summary>
    /// codigo_interno de la especificacion: unico dentro del gimnasio. Es nullable porque los
    /// equipos dados de alta desde Operaciones antes de esta columna no tienen ninguno, y Postgres
    /// trata los NULL como distintos, asi que varias fichas sin codigo no chocan entre si (el mismo
    /// motivo por el que Gym.Code puede ser nulo).
    /// </summary>
    public string? InternalCode { get; set; }

    /// <summary>La zona del gimnasio donde esta. Es lo que el socio necesita para encontrarla (HU-13).</summary>
    public string? Zone { get; set; }

    /// <summary>
    /// Cuantas hay del mismo modelo. Dos prensas identicas son una ficha con dos unidades, no dos
    /// fichas: si fueran dos, el codigo interno tendria que ser distinto en cada una y el socio
    /// veria dos maquinas donde el gimnasio tiene una sola posicion en el plano.
    /// </summary>
    public int Units { get; set; } = 1;

    /// <summary>"Operativo", "Mantenimiento" o "Fuera de servicio" (ver <see cref="MachineRules"/>).</summary>
    public string Status { get; set; } = MachineRules.Available;

    public DateOnly? NextMaintenance { get; set; }

    /// <summary>
    /// Borrado logico, como en el resto del proyecto. Aqui ademas es obligatorio: desde que un
    /// ejercicio puede apuntar a la maquina, y la FK es Restrict, un borrado fisico fallaria en
    /// cuanto la maquina estuviera en uso.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Gym? Gym { get; set; }
}
