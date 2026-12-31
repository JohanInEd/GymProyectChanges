namespace GymSaaS.Application.DTOs.Auth;

// GymCode es opcional para no tocar el login del personal, que sigue entrando solo con correo y
// contrasena. Para las cuentas de socio si es obligatorio: ver AuthController.Login.
public sealed record LoginRequest(string Email, string Password, string? GymCode = null);
