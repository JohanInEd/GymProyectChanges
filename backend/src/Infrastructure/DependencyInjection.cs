using GymSaaS.Application.Abstractions;
using GymSaaS.Application.Services;
using GymSaaS.Domain.Entities;
using GymSaaS.Infrastructure.Auth;
using GymSaaS.Infrastructure.Billing;
using GymSaaS.Infrastructure.CheckIns;
using GymSaaS.Infrastructure.Email;
using GymSaaS.Infrastructure.Persistence;
using GymSaaS.Infrastructure.Tenancy;
using GymSaaS.Infrastructure.Time;
using GymSaaS.Infrastructure.Training;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace GymSaaS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'DefaultConnection' is required.");
        }

        var postgresOptions = configuration.GetSection("Postgres").Get<PostgresOptions>() ?? new PostgresOptions();

        services.AddHttpContextAccessor();
        // "Hoy" en la hora del gimnasio y no en UTC; ver IGymClock. TryAdd para que las pruebas puedan
        // poner su propio reloj.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IGymClock, GymClock>();
        services.AddScoped<ITenantProvider, ClaimsTenantProvider>();
        services.AddScoped<IMembershipStatusService, MembershipStatusService>();
        services.AddScoped<IInviteCodeService, InviteCodeService>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<ISubscriptionAccessService, SubscriptionAccessService>();
        services.Configure<BillingOptions>(configuration.GetSection("Billing"));
        services.AddScoped<IAttendanceMaintenanceService, AttendanceMaintenanceService>();
        services.Configure<CheckInOptions>(configuration.GetSection("CheckIn"));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.PostConfigure<EmailOptions>(options =>
        {
            if (string.IsNullOrWhiteSpace(options.ApiKey))
            {
                var fallbackKey = configuration["Email:ApiKey"];
                if (string.IsNullOrWhiteSpace(fallbackKey))
                {
                    fallbackKey = configuration["RESEND_API_KEY"];
                }

                if (!string.IsNullOrWhiteSpace(fallbackKey))
                {
                    options.ApiKey = fallbackKey;
                }
            }
        });
        services.AddScoped<ConsoleEmailSender>();
        services.AddHttpClient<ResendEmailSender>((sp, client) =>
        {
            var emailOptions = sp.GetRequiredService<IOptions<EmailOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(emailOptions.BaseUrl)
                ? "https://api.resend.com"
                : emailOptions.BaseUrl;
            client.BaseAddress = new Uri($"{baseUrl.TrimEnd('/')}/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IEmailSender>(sp =>
        {
            var emailOptions = sp.GetRequiredService<IOptions<EmailOptions>>().Value;
            return !string.IsNullOrWhiteSpace(emailOptions.ApiKey)
                ? sp.GetRequiredService<ResendEmailSender>()
                : sp.GetRequiredService<ConsoleEmailSender>();
        });
        // Los archivos de los ejercicios, hoy en bytea. Cambiar de almacenamiento (S3 cuando la base
        // crezca) es sustituir esta linea; ver PostgresExerciseMediaStore para el razonamiento.
        services.AddScoped<IExerciseMediaStore, PostgresExerciseMediaStore>();
        // Lo comparten el entrenador (/api/routines) y el socio (/api/me/routines): la misma rutina
        // armada igual, con la regla de no leer nunca los bytes de la imagen en un solo sitio.
        services.AddScoped<IRoutineReadService, RoutineReadService>();
        // Lo mismo para el plan de alimentacion: /api/meal-plans y /api/me/meal-plans.
        services.AddScoped<IMealPlanReadService, MealPlanReadService>();

        // El cruce de lo prescrito con lo cumplido, detras de una interfaz por lo mismo: la cuenta
        // tiene que ser una sola.
        services.AddScoped<IAdherenceReadService, AdherenceReadService>();
        // Siembra la biblioteca con el catalogo estandar para que ningun gimnasio empiece sin
        // ejercicios que asignar. La llaman el registro y el arranque, detras de Seed:ExerciseLibrary.
        services.AddScoped<IExerciseLibrarySeeder, ExerciseLibrarySeeder>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.Configure<JwtOptions>(configuration.GetSection("Jwt"));
        services.Configure<AccountLockoutOptions>(configuration.GetSection("AccountLockout"));

        services.AddDbContext<GymSaaSDbContext>(options =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.CommandTimeout(postgresOptions.CommandTimeoutSeconds));

            if (postgresOptions.EnableSensitiveDataLogging)
            {
                options.EnableSensitiveDataLogging();
            }
        });

        return services;
    }
}
