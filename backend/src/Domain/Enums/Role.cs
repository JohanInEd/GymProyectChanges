namespace GymSaaS.Domain.Enums;

public enum Role
{
    Owner = 0,
    Admin = 1,
    Reception = 2,
    Trainer = 3,

    // El socio del gimnasio, que entra a ver lo suyo. No es personal del gimnasio: la politica
    // "TenantStaff" lo excluye explicitamente, asi que no alcanza ningun controlador de gestion.
    Client = 4
}
