using GymSaaS.Application.DTOs.Training;

namespace GymSaaS.Application.Abstractions;

/// <summary>
/// Leer rutinas ya armadas para pintarse. Existe como servicio y no como metodo privado de un
/// controlador porque hay dos que necesitan exactamente el mismo resultado desde politicas distintas:
/// el entrenador desde <c>/api/routines</c> y el socio desde <c>/api/me/routines</c>. Duplicar el
/// armado seria duplicar tambien la regla de no leer nunca los bytes de la imagen, que es la que se
/// olvida.
/// </summary>
public interface IRoutineReadService
{
    /// <param name="memberId">Solo las de este socio. Nulo = todas las del gimnasio.</param>
    /// <param name="trainerId">Solo las de este entrenador. Nulo = de cualquiera.</param>
    /// <param name="includeInactive">Incluir tambien las borradas logicamente.</param>
    /// <param name="onlyCurrent">Solo las que cubren el dia de hoy, que es lo que ve el socio.</param>
    /// <param name="since">
    /// Ventana hacia atras: descarta las rutinas que terminaron antes de esta fecha. Nulo = sin
    /// limite, que es como se comportaba antes de existir el historial del socio. Se compara contra
    /// <c>EndDate</c> para poder usar el indice (TenantId, MemberId, EndDate).
    /// </param>
    Task<IReadOnlyList<RoutineDto>> ListAsync(
        Guid? memberId,
        Guid? trainerId,
        bool includeInactive,
        bool onlyCurrent,
        DateOnly? since,
        CancellationToken cancellationToken);

    Task<RoutineDto?> GetAsync(Guid id, CancellationToken cancellationToken);
}
