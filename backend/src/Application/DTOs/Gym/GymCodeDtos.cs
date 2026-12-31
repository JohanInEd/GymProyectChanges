namespace GymSaaS.Application.DTOs.Gym;

// Se devuelve el nombre (y la ciudad) del gimnasio para que el cliente confirme antes de seguir.
// Con codigos de 4 digitos un error de tecleo cae facilmente en otro gimnasio que si existe, y sin
// esta confirmacion el socio entraria al gimnasio equivocado sin enterarse.
public sealed record ValidateGymCodeResponse(bool IsValid, string? GymName, string? City, string? LogoUrl = null);

// Lo que recepcion necesita dictarle al socio para que entre: el codigo del gimnasio y el correo
// con el que quedo registrado. La contrasena no vuelve aqui: la escribe recepcion en la peticion y
// de ella solo se guarda el hash.
public sealed record MemberAccessRequest(string Password);

public sealed record MemberAccessResponse(string Email, string GymCode, bool Created);
