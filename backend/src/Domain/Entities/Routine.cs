using GymSaaS.Domain.Common;
using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// La rutina que un entrenador le asigna a un socio (especificacion 4.4, modulo 6).
/// <para>
/// El periodo se guarda como dos fechas y no como "duracion": es lo que hace que la pantalla del
/// socio pueda responder "?que me toca hoy?" con una comparacion, sin recalcular nada ni depender de
/// la fecha en que se creo. <see cref="Scope"/> se conserva igual porque es la decision que tomo el
/// entrenador, y de ella depende como se muestra (un dia suelto no se pinta como un calendario).
/// </para>
/// <para>
/// Varias rutinas vigentes a la vez son legitimas y no se cierran unas a otras: "hoy toca pierna"
/// sobre un plan semanal es exactamente como trabaja un entrenador. La pantalla del socio muestra
/// todas las que cubren el dia, cada una con su nombre, en lugar de elegir una en silencio.
/// </para>
/// </summary>
public sealed class Routine : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid MemberId { get; set; }

    /// <summary>
    /// entrenador_id de la especificacion: el <see cref="User"/> con rol Trainer al que se le
    /// atribuye. Nullable porque el propietario o un administrador tambien pueden asignar una rutina
    /// sin ser entrenadores de nadie, y forzarles a elegir un entrenador ajeno seria inventar un dato.
    /// </summary>
    public Guid? TrainerId { get; set; }

    public required string Name { get; set; }

    public RoutineScope Scope { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// Los dias exactos en los que el socio entrena: el 2, el 5, el 10, el 20 y el 30, y no "del 2 al
    /// 30". Es lo que decide si la rutina se ve hoy, asi que <see cref="StartDate"/> y
    /// <see cref="EndDate"/> pasan a ser el primero y el ultimo de esta lista — se conservan como
    /// columnas porque son con lo que se ordena el historial y con lo que esta hecho el indice.
    /// <para>
    /// Nunca esta vacia. Una peticion que no manda dias (la forma que tenia esta API antes de que el
    /// calendario permitiera marcarlos) se rellena con todos los dias del periodo del alcance, asi que
    /// aguas abajo hay un solo modelo que leer y no dos.
    /// </para>
    /// </summary>
    public List<DateOnly> Days { get; set; } = new();

    public string? Notes { get; set; }

    /// <summary>Quien la creo, por nombre, igual que <see cref="ProgressNote.Author"/>.</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Borrado logico, como en el resto del proyecto: el historial del socio no se destruye.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Member? Member { get; set; }
    public List<RoutineExercise> Exercises { get; set; } = new();
}
