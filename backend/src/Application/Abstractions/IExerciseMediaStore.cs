using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;

namespace GymSaaS.Application.Abstractions;

/// <summary>
/// Donde viven la imagen y la animacion de un ejercicio.
/// <para>
/// Existe esta abstraccion aunque hoy solo tenga una implementacion (bytes en Postgres) porque la
/// decision de almacenamiento es la que mas cara resulta de revertir: mudarse a S3 cuando la base
/// crezca tiene que ser una clase nueva mas una copia de datos, no un cambio de esquema repartido
/// por los controladores. Nada fuera de la implementacion sabe que los bytes estan en la base.
/// </para>
/// </summary>
public interface IExerciseMediaStore
{
    /// <summary>
    /// Deja el archivo listo para guardarse junto al ejercicio, reemplazando el que hubiera de ese
    /// mismo tipo. <b>No hace SaveChanges a proposito</b>: quien llama es el dueno de la
    /// transaccion, y es lo que impide que exista un ejercicio sin su imagen obligatoria.
    /// </summary>
    void Stage(Exercise exercise, ExerciseMediaKind kind, ExerciseMediaUpload upload);

    /// <summary>El archivo para servirlo, o null si el ejercicio no tiene uno de ese tipo.</summary>
    Task<ExerciseMediaFile?> OpenAsync(Guid exerciseId, ExerciseMediaKind kind, CancellationToken cancellationToken);
}

/// <summary>Un archivo recien subido, ya leido y validado.</summary>
public sealed record ExerciseMediaUpload(byte[] Bytes, string ContentType, string? FileName);

/// <summary>Un archivo guardado, listo para escribirse en la respuesta.</summary>
public sealed record ExerciseMediaFile(byte[] Bytes, string ContentType, string ContentHash);
