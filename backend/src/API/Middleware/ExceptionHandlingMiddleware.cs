using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GymSaaS.API.Middleware;

/// <summary>
/// Catches unhandled exceptions, logs them, and returns a clean JSON string body
/// (matching the plain-string error shape the frontend already knows how to surface).
/// Outermost middleware so it wraps the whole pipeline.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            && !context.Response.HasStarted)
        {
            // Una carrera perdida contra un indice unico (dos recepcionistas con el mismo socio, un doble
            // toque en el telefono) no es un error del servidor: el dato ya existe. 409 con un mensaje que
            // se puede leer, en lugar de un 500 que parece una caida.
            _logger.LogWarning(ex, "Unique violation for {Method} {Path}", context.Request.Method, context.Request.Path);

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(
                "Ese registro ya existe o cambio mientras lo guardabas. Actualiza la pantalla e intenta de nuevo."));
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unhandled exception for {Method} {Path}",
                context.Request.Method,
                context.Request.Path);

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            var payload = JsonSerializer.Serialize("Ocurrio un error inesperado. Intenta de nuevo.");
            await context.Response.WriteAsync(payload);
        }
    }
}
