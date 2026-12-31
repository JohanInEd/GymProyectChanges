using System.Security.Cryptography;
using GymSaaS.Application.Abstractions;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.Infrastructure.Training;

/// <summary>
/// Los bytes en una columna bytea de Postgres, en la tabla ExerciseMedia.
/// <para>
/// Se eligio esto por encima de un volumen montado y de S3 por una razon concreta de este proyecto:
/// la imagen es obligatoria y HU-10 prohibe mostrar un icono roto, asi que perderla rompe la
/// funcion — y el unico respaldo que existe aqui <i>y que se ha restaurado de verdad</i> es
/// <c>pg_dump</c>. Un volumen queda fuera de el en silencio; S3 necesita su propio respaldo. Encima,
/// los respaldos de produccion en Coolify todavia no estan configurados, y anadir un segundo
/// problema de durabilidad antes de resolver el primero es como se pierden datos.
/// </para>
/// <para>
/// Lo que esto cuesta, para cuando toque cambiarlo: la base crece con los archivos, cada lectura
/// pasa por la API en lugar de por un CDN y <c>pg_dump</c> se vuelve lento. Con tope de 2 MB + 3 MB
/// por ejercicio y bibliotecas de decenas de ejercicios por gimnasio, el momento de mudarse a S3 es
/// cuando la suma se acerque a las decenas de GB.
/// </para>
/// </summary>
public sealed class PostgresExerciseMediaStore : IExerciseMediaStore
{
    private readonly GymSaaSDbContext _dbContext;

    public PostgresExerciseMediaStore(GymSaaSDbContext dbContext) => _dbContext = dbContext;

    public void Stage(Exercise exercise, ExerciseMediaKind kind, ExerciseMediaUpload upload)
    {
        // Un ejercicio tiene como maximo un archivo de cada tipo: subir una segunda imagen reemplaza
        // la anterior en lugar de acumular versiones que ninguna pantalla sabria elegir.
        var existing = exercise.Media.SingleOrDefault(m => m.Kind == kind);
        if (existing is not null)
        {
            _dbContext.Remove(existing);
            exercise.Media.Remove(existing);
        }

        var media = new ExerciseMedia
        {
            Id = Guid.NewGuid(),
            TenantId = exercise.TenantId,
            ExerciseId = exercise.Id,
            Kind = kind,
            ContentType = upload.ContentType,
            FileName = upload.FileName,
            ByteSize = upload.Bytes.Length,
            ContentHash = Convert.ToHexString(SHA256.HashData(upload.Bytes)).ToLowerInvariant(),
            Bytes = upload.Bytes
        };

        exercise.Media.Add(media);
        _dbContext.Add(media);
    }

    public async Task<ExerciseMediaFile?> OpenAsync(
        Guid exerciseId,
        ExerciseMediaKind kind,
        CancellationToken cancellationToken)
    {
        // El filtro por tenant de ExerciseMedia ya impide leer el archivo de otro gimnasio aunque se
        // conozca el id exacto del ejercicio.
        var media = await _dbContext.ExerciseMedia
            .AsNoTracking()
            .Where(m => m.ExerciseId == exerciseId && m.Kind == kind)
            .Select(m => new ExerciseMediaFile(m.Bytes, m.ContentType, m.ContentHash))
            .SingleOrDefaultAsync(cancellationToken);

        return media;
    }
}
