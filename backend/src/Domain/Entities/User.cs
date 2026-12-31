using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Entities;

public sealed class User
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public required string FullName { get; set; }
    public Role Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Solo para Role.Client: apunta a la ficha que recepcion ya creo. La cuenta es la llave para
    // entrar; el Member sigue siendo el registro del negocio, con sus pagos, mensualidad,
    // asistencias y progreso. Nulo para el personal del gimnasio, que no tiene ficha de socio.
    // Deliberadamente sin propiedad de navegacion: Member tiene filtro por tenant y el login
    // ocurre antes de que exista contexto de tenant.
    public Guid? MemberId { get; set; }

    // Per-account brute-force protection, independent of the IP-based rate limiter in Program.cs.
    // Reset to 0 on a successful login; when it reaches the configured threshold the account is
    // locked until LockoutEndsAt. See AuthController.Login and LockoutOptions.
    public int FailedLoginAttempts { get; set; }
    public DateTimeOffset? LockoutEndsAt { get; set; }

    // Viaja en el token (claim "sv") y se compara en cada peticion. Subirlo cierra todas las sesiones
    // abiertas de la cuenta al instante: desactivarla, cambiarle la contrasena o dar de baja al socio.
    // Antes un token emitido seguia valiendo hasta su vencimiento, 12 horas despues.
    public int SessionVersion { get; set; }

    public Gym? Gym { get; set; }
}
