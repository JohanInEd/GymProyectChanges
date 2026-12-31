using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Graba el SQL que EF ejecuta, para poder afirmar cosas sobre la <i>consulta</i> y no solo sobre la
/// respuesta.
/// <para>
/// Existe por un caso concreto: el listado de la biblioteca de ejercicios no debe leer los bytes de
/// las imagenes. Ese coste esta en la base y en la memoria del servidor, no en el cuerpo de la
/// respuesta — el DTO nunca serializa los archivos. Se intento primero medir el tamano del JSON, y
/// <b>no detecta el problema</b>: poniendo de vuelta el Include de la multimedia, el JSON sigue
/// pesando lo mismo y la prueba pasaba igual. Mirar el SQL si lo detecta.
/// </para>
/// <para>
/// Todas las clases de prueba comparten la coleccion <see cref="ApiCollection"/>, que xUnit ejecuta
/// en serie, asi que un grabador compartido no se pisa entre pruebas.
/// </para>
/// </summary>
public sealed class SqlRecorder : DbCommandInterceptor
{
    private readonly List<string> _commands = new();
    private bool _recording;

    /// <summary>Empieza a grabar y borra lo anterior. Al liberar el resultado, deja de grabar.</summary>
    public IDisposable Record()
    {
        lock (_commands)
        {
            _commands.Clear();
            _recording = true;
        }

        return new Session(this);
    }

    public IReadOnlyList<string> Commands
    {
        get
        {
            lock (_commands)
            {
                return _commands.ToList();
            }
        }
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Capture(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Capture(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void Capture(DbCommand command)
    {
        lock (_commands)
        {
            if (_recording)
            {
                _commands.Add(command.CommandText);
            }
        }
    }

    private void Stop()
    {
        lock (_commands)
        {
            _recording = false;
        }
    }

    private sealed class Session : IDisposable
    {
        private readonly SqlRecorder _recorder;

        public Session(SqlRecorder recorder) => _recorder = recorder;

        public void Dispose() => _recorder.Stop();
    }
}
