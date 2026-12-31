using GymSaaS.Application.DTOs.Training;

namespace GymSaaS.Application.Abstractions;

/// <summary>
/// Cruza lo prescrito con lo cumplido. Vive detras de una interfaz como
/// <see cref="IRoutineReadService"/> por la misma razon: la cuenta es la misma se pida desde la
/// pantalla del entrenador o desde cualquier sitio que la necesite despues (un resumen del
/// propietario, un aviso), y tenerla escrita dos veces es tenerla mal en uno de los dos.
/// </summary>
public interface IAdherenceReadService
{
    /// <summary>
    /// Como van los socios en los ultimos <paramref name="days"/> dias, hoy incluido.
    /// </summary>
    /// <param name="trainerId">
    /// Filtra por el entrenador <b>del socio</b> (<c>Member.TrainerId</c>), no por quien firmo la
    /// rutina. Es el "mis clientes" de la pantalla: si un companero cubre una baja y le asigna la
    /// rutina a un socio mio, sigue siendo mi socio y quiero verlo.
    /// </param>
    Task<IReadOnlyList<MemberAdherenceDto>> ListAsync(
        Guid? memberId,
        Guid? trainerId,
        int days,
        CancellationToken cancellationToken);
}
