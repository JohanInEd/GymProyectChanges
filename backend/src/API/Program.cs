using System.Text;
using System.Threading.RateLimiting;
using GymSaaS.API.Middleware;
using GymSaaS.Application.Abstractions;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure;
using GymSaaS.Infrastructure.Auth;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Configuration section 'Jwt' is required.");

// El placeholder que viene en appsettings.json esta publicado en GitHub, y mide 52 caracteres: pasa
// de sobra el minimo de HMAC-SHA256, asi que la aplicacion arrancaba con el sin ningun sintoma
// visible. Con esa clave cualquiera puede firmar un token para cualquier gimnasio — con el rol que
// quiera — y todo el aislamiento por tenant queda decorativo. Un despliegue mal configurado tiene
// que caerse en el arranque, no atender trafico creyendose seguro.
if (jwtOptions.SigningKey.StartsWith("REPLACE_WITH", StringComparison.OrdinalIgnoreCase)
    || jwtOptions.SigningKey.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey sigue siendo el placeholder publico o es demasiado corta. Configura " +
        "Jwt__SigningKey en el entorno con un secreto aleatorio de al menos 32 caracteres.");
}

builder.Services.AddControllers();
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields =
        Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.RequestMethod |
        Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.RequestPath |
        Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.ResponseStatusCode |
        Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.Duration;
});
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        // Un token firmado no basta: la cuenta tiene que seguir activa y en la misma version de sesion.
        // Sin esto, desactivar a alguien o cambiarle la contrasena solo afectaba al proximo login y el
        // token ya emitido seguia abriendo todo hasta 12 horas despues. Es una consulta por clave
        // primaria por peticion.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                if (!Guid.TryParse(principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var userId))
                {
                    context.Fail("Token sin usuario.");
                    return;
                }

                var dbContext = context.HttpContext.RequestServices.GetRequiredService<GymSaaSDbContext>();
                var account = await dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.IsActive, u.SessionVersion })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

                // Los tokens emitidos antes de este cambio no traen el claim: cuentan como version 0.
                var claimed = int.TryParse(principal!.FindFirst(JwtTokenService.SessionVersionClaimType)?.Value, out var version)
                    ? version
                    : 0;

                if (account is null || !account.IsActive || account.SessionVersion != claimed)
                {
                    context.Fail("La sesion ya no es valida.");
                }
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    // Hasta que existio Role.Client, "estar autenticado" y "ser del personal" eran lo mismo, asi que
    // RequireAuthenticatedUser() bastaba. Ya no: un socio autenticado tambien pasa ese filtro, y con
    // el habria alcanzado los 11 controladores de gestion (la lista completa de socios del gimnasio,
    // las finanzas, la nomina). Los roles se enumeran de forma explicita para que agregar un rol
    // nuevo no conceda acceso al personal por descuido.
    options.AddPolicy("TenantStaff", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(
            nameof(Role.Owner),
            nameof(Role.Admin),
            nameof(Role.Reception),
            nameof(Role.Trainer)));

    // Lo que ve el socio de si mismo. Todavia sin controladores propios: la rutina y la
    // alimentacion son el paso siguiente.
    options.AddPolicy("Client", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(nameof(Role.Client)));

    // Las tres politicas del dominio de entrenamiento salen de la matriz 2.2 de la especificacion,
    // que reparte los permisos mas fino que "personal si / personal no". Los roles se enumeran uno a
    // uno en las tres, por el mismo motivo que en TenantStaff: que un rol nuevo no herede accesos.

    // Maquinas: admin C L E X, entrenador L. Tambien los planes y precios, cuando toque.
    options.AddPolicy("GymAdmin", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(nameof(Role.Owner), nameof(Role.Admin)));

    // Mostrador: check-in e inventario. Recepcion si, entrenador no (auth.js no le da "checkin" ni
    // "inventory"). Finanzas, Operaciones y la configuracion del gimnasio van con GymAdmin.
    options.AddPolicy("FrontDesk", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(nameof(Role.Owner), nameof(Role.Admin), nameof(Role.Reception)));

    // Ejercicios propios del gimnasio: admin C L E X, entrenador C L E. El entrenador escribe la
    // biblioteca pero no borra de ella; el borrado es la unica accion que se queda en GymAdmin.
    options.AddPolicy("TrainingAuthor", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(nameof(Role.Owner), nameof(Role.Admin), nameof(Role.Trainer)));

    // Leer el catalogo (maquinas y ejercicios): todos los roles, incluido el socio, que necesita el
    // nombre, el codigo y la zona de la maquina desde su rutina (HU-13) y la ficha del ejercicio con
    // su imagen. Es deliberadamente mas amplia que TenantStaff, y es la unica politica que lo es: se
    // aplica solo a lecturas de un catalogo del propio gimnasio, sin datos de personas.
    options.AddPolicy("TrainingRead", policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(
            nameof(Role.Owner),
            nameof(Role.Admin),
            nameof(Role.Reception),
            nameof(Role.Trainer),
            nameof(Role.Client)));
});
// En produccion la API esta detras del proxy de Coolify, asi que RemoteIpAddress es la IP del proxy
// para todo el mundo y el limitador por IP se volvia un solo cupo de 10 logins por minuto para toda la
// plataforma. Se toma la IP del cliente de X-Forwarded-For, solo el ultimo salto (el que agrega el
// proxy), para que un cliente no pueda inventarse otra IP poniendo la cabecera el mismo.
// ForwardedHeaders:Enabled=false lo apaga si la API llega a exponerse sin proxy delante.
var forwardedHeadersEnabled = builder.Configuration.GetValue("ForwardedHeaders:Enabled", true);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod());
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Anonymous, credential-guessable endpoints (login, gym registration, invite-code
    // validate/redeem) are limited per client IP so a script can't brute-force them.
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.OnRejected = (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        return new ValueTask(context.HttpContext.Response.WriteAsync(
            "\"Demasiados intentos. Espera un momento e intenta de nuevo.\"",
            cancellationToken));
    };
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<GymSaaSDbContext>();
    dbContext.Database.Migrate();

    // Rellena la biblioteca de cada gimnasio con el catalogo que le falte: los creados antes de que se
    // sembrara solo, o donde el sembrado del registro fallo. Es idempotente -por la regla de omitir lo
    // que ya existe, pasar por un gimnasio ya completo agrega cero- y va detras del flag
    // Seed:ExerciseLibrary, que tambien es el kill switch si alguna vez estorba.
    if (app.Configuration.GetValue("Seed:ExerciseLibrary", true))
    {
        scope.ServiceProvider
            .GetRequiredService<IExerciseLibrarySeeder>()
            .BackfillAllGymsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }
}

if (forwardedHeadersEnabled)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseHttpLogging();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
// After authorization: the tenant is already established from the signed token, so this only has to
// decide whether that gym is still paying. Reads are never blocked.
app.UseMiddleware<SubscriptionEnforcementMiddleware>();
app.UseRateLimiter();
app.MapControllers();

app.Run();

// Exposed so the integration tests can boot the real application through
// WebApplicationFactory<Program> instead of re-declaring the pipeline.
public partial class Program;
