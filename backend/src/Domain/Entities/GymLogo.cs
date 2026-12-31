namespace GymSaaS.Domain.Entities;

/// <summary>
/// Logo personalizado del gimnasio, almacenado aparte de <see cref="Gym"/> para que las consultas
/// normales al gimnasio nunca carguen los bytes de la imagen. Relacion 1:1 con <see cref="Gym"/>.
/// <para>
/// Intencionalmente no implementa <c>ITenantScoped</c> (igual que <see cref="Gym"/>): es parte del
/// propio tenant y debe poderse servir de forma anonima por el codigo del gimnasio antes del login
/// del socio. Las escrituras estan acotadas a <c>CurrentTenantId</c> bajo la politica <c>GymAdmin</c>.
/// </para>
/// </summary>
public sealed class GymLogo
{
    public Guid GymId { get; set; }
    public Gym Gym { get; set; } = null!;

    public required string ContentType { get; set; }
    public required string ContentHash { get; set; }
    public required byte[] Bytes { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
