using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

public sealed class Member : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? DocumentNumber { get; set; }
    public string? Gender { get; set; }

    // La ficha del cliente muestra la fecha de nacimiento, asi que hay que guardarla: antes
    // solo se almacenaba Age, que el formulario deriva de ella, y el dato original se perdia.
    // Age se conserva tal cual para no romper lo que ya lo lee.
    public DateOnly? BirthDate { get; set; }
    public int? Age { get; set; }

    // Current body metrics (snapshot). Historical measurements live in ProgressRecord.
    public decimal? HeightCm { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? ChestCm { get; set; }
    public decimal? ArmCm { get; set; }
    public decimal? WaistCm { get; set; }
    public decimal? HipCm { get; set; }
    public decimal? LegCm { get; set; }

    /// <summary>
    /// El entrenador asignado: un <see cref="User"/> del mismo gimnasio con rol Trainer. Es la
    /// relacion que 8.2 llama "mis clientes" y de la que cuelga el entrenador_id de una rutina.
    /// <para>
    /// Una sola columna y no una tabla de union: un socio tiene un entrenador a la vez, que es lo que
    /// la pantalla siempre mostro (una etiqueta por miembro). Si algun dia un socio necesita varios,
    /// esto se convierte en tabla; al contrario no se puede volver sin decidir cual de los varios era
    /// el bueno.
    /// </para>
    /// </summary>
    public Guid? TrainerId { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Cuando el socio autorizo, desde su app, que su entrenador y el gimnasio traten sus datos de salud y
    /// habitos (evaluacion y registro de comidas). Son datos sensibles (Ley 1581 de 2012): sin esta fecha
    /// no se pueden guardar ni mostrar. Solo el socio la pone, y solo el socio la retira (vuelve a null):
    /// retirarla oculta al personal todo lo que habia dado, aunque las filas sigan existiendo.
    /// </summary>
    public DateTimeOffset? HealthDataConsentAt { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();

    public Gym? Gym { get; set; }
    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
}
