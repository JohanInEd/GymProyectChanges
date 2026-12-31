using GymSaaS.Domain.Common;
using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// La imagen o la animacion de un ejercicio, guardadas como bytes en Postgres.
/// <para>
/// Tabla aparte de <see cref="Exercise"/> a proposito. Con los bytes en la misma fila, cualquier
/// consulta que liste la biblioteca los traeria consigo: EF materializa todas las columnas
/// escalares de la entidad salvo que la consulta proyecte a mano, y un listado de 60 ejercicios
/// pasaria de unos kilobytes a cientos de megabytes sin que nadie lo pidiera.
/// </para>
/// <para>
/// Por que en la base y no en un volumen ni en S3: <c>imagen_url</c> es obligatoria y HU-10 prohibe
/// mostrar un icono roto, asi que perder el archivo rompe la funcion. El unico respaldo que existe
/// en este proyecto y que se ha restaurado de verdad es <c>pg_dump</c> (ver scripts/backup-db.sh);
/// un volumen queda fuera de el sin avisar y S3 necesita su propio respaldo. Todo esto vive detras
/// de <c>IExerciseMediaStore</c>, asi que mudarse a S3 mas adelante es una clase nueva y una copia
/// de datos, no un cambio de esquema.
/// </para>
/// </summary>
public sealed class ExerciseMedia : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ExerciseId { get; set; }

    public ExerciseMediaKind Kind { get; set; }

    public required string ContentType { get; set; }

    /// <summary>El nombre con el que se subio, solo para que el entrenador reconozca el archivo.</summary>
    public string? FileName { get; set; }

    public int ByteSize { get; set; }

    /// <summary>
    /// SHA-256 del contenido, en hexadecimal. Va en la URL que consume el frontend, asi que la URL
    /// cambia cuando cambia el archivo y no cuando no: es lo que permite cachear la respuesta de
    /// forma agresiva sin arriesgarse a servir la animacion anterior.
    /// </summary>
    public required string ContentHash { get; set; }

    public required byte[] Bytes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Exercise? Exercise { get; set; }
}
