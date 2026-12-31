using GymSaaS.Domain.Common;

namespace GymSaaS.Application.Abstractions;

/// <summary>
/// Siembra la biblioteca de ejercicios de un gimnasio con el catalogo estandar
/// (<c>ExercisePresets</c>), para que el entrenador tenga algo que asignar el primer dia y rara vez
/// tenga que crear un ejercicio a mano.
/// <para>
/// Es una operacion <b>pura</b>: siembra cuando se la llama. Quien decide si se hace automaticamente
/// es quien la invoca — el registro de un gimnasio y el arranque de la aplicacion — detras del flag
/// <c>Seed:ExerciseLibrary</c>. Asi las pruebas pueden ejercitarla directamente con el disparo
/// automatico apagado, sin alterar el resto de la suite.
/// </para>
/// </summary>
public interface IExerciseLibrarySeeder
{
    /// <summary>
    /// Pone al dia la biblioteca del gimnasio con el catalogo estandar: <see cref="SyncAsync"/> con
    /// <c>ExercisePresets.All</c>. Devuelve cuantos ejercicios creo.
    /// </summary>
    Task<int> SeedAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Sincroniza la biblioteca del gimnasio con el catalogo dado, identificando cada ficha por su
    /// <b>clave</b> y no por su nombre:
    /// <list type="bullet">
    /// <item>La ficha que le falta se crea, salvo que el nombre ya lo use otro ejercicio del gimnasio.</item>
    /// <item>La que tiene sin editar (ver <c>ExerciseCatalogSync</c>) se actualiza si la ficha cambio,
    /// nombre incluido.</item>
    /// <item>La que el gimnasio personalizo o borro no se toca: un borrado no la hace volver.</item>
    /// </list>
    /// Los ejercicios de antes de la clave se ligan a su ficha por nombre la primera vez. Idempotente.
    /// Recibe el catalogo para que las pruebas puedan simular una version nueva de una ficha.
    /// </summary>
    Task<ExerciseLibrarySyncResult> SyncAsync(
        Guid tenantId,
        IReadOnlyList<ExercisePreset> catalogue,
        CancellationToken cancellationToken);

    /// <summary>
    /// Ejecuta <see cref="SeedAsync"/> sobre <b>cada</b> gimnasio, para que ninguno se quede sin el
    /// catalogo estandar (los creados antes de que se sembrara solo, o donde el sembrado del registro
    /// fallo) y para que las fichas corregidas lleguen a las copias sin editar. Devuelve el total creado.
    /// </summary>
    Task<int> BackfillAllGymsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Lo que hizo una sincronizacion: <paramref name="Created"/> fichas nuevas, <paramref name="Updated"/>
/// copias sin editar que se pusieron al dia y <paramref name="Linked"/> ejercicios de antes de la clave
/// que se ligaron a su ficha por nombre.
/// </summary>
public sealed record ExerciseLibrarySyncResult(int Created, int Updated, int Linked);
