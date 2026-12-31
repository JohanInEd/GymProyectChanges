using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// ejercicio_maquina de la especificacion (4.3): la relacion N:M entre un ejercicio y las maquinas
/// en las que se puede hacer. N:M y no una sola FK porque un press de banca se puede hacer en la
/// banca con barra o en la maquina de press, y porque la misma polea sirve para media biblioteca.
/// <para>
/// <see cref="IsPrimary"/> marca la que se muestra primero en la rutina y la que decide si el
/// ejercicio aparece como no disponible cuando esa maquina entra en mantenimiento.
/// </para>
/// </summary>
public sealed class ExerciseMachine : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ExerciseId { get; set; }

    /// <summary>La maquina, que es una fila de Equipment (ver esa entidad para el porque).</summary>
    public Guid MachineId { get; set; }

    public bool IsPrimary { get; set; }

    public Exercise? Exercise { get; set; }
    public Equipment? Machine { get; set; }
}
