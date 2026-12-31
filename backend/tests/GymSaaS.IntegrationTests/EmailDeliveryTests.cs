using System.Net;
using System.Text.Json;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.Email;
using GymSaaS.Infrastructure;
using GymSaaS.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Pruebas del envio transaccional con Resend y de las plantillas HTML/texto de Gym Assist:
/// contrato HTTP de <see cref="ResendEmailSender"/>, reintentos solo en errores transitorios
/// (429 / 5xx / red), fallback offline a <see cref="ConsoleEmailSender"/> cuando no hay API key,
/// y estructura + escape HTML seguro de <see cref="GymEmailTemplates"/>.
/// </summary>
public sealed class EmailDeliveryTests
{
    [Fact]
    public void DependencyInjection_falls_back_to_ConsoleEmailSender_when_api_key_is_unset()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=GymSaaS_Test;Username=postgres"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

        Assert.IsType<ConsoleEmailSender>(sender);
    }

    [Theory]
    [InlineData("Email:ApiKey", "re_test_123456")]
    [InlineData("RESEND_API_KEY", "re_env_789012")]
    public void DependencyInjection_resolves_ResendEmailSender_when_api_key_is_configured(string configKey, string apiKey)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=GymSaaS_Test;Username=postgres",
                [configKey] = apiKey
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

        Assert.IsType<ResendEmailSender>(sender);
    }

    [Fact]
    public async Task ResendEmailSender_posts_expected_payload_and_headers_without_exposing_key()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            capturedRequest = req;
            capturedBody = await req.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"email_01JTESTRESEND"}""")
            };
        });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.resend.com/")
        };

        var options = Options.Create(new EmailOptions
        {
            ApiKey = "re_live_secret_token",
            From = "Gym Assist <onboarding@resend.dev>",
            ReplyTo = "soporte@gymassist.online"
        });

        var sender = new ResendEmailSender(
            httpClient,
            options,
            NullLogger<ResendEmailSender>.Instance,
            TimeProvider.System);

        await sender.SendAsync(new EmailMessage(
            ToEmail: "owner@gym.test",
            Subject: "Verifica tu correo - Gym Assist",
            HtmlBody: "<p>Hola</p>",
            TextBody: "Hola",
            IdempotencyKey: "gym-welcome-abc123"));

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal("https://api.resend.com/emails", capturedRequest.RequestUri?.ToString());
        Assert.Equal("Bearer", capturedRequest.Headers.Authorization?.Scheme);
        Assert.Equal("re_live_secret_token", capturedRequest.Headers.Authorization?.Parameter);
        Assert.Equal("gym-welcome-abc123", capturedRequest.Headers.GetValues("Idempotency-Key").Single());

        using var doc = JsonDocument.Parse(capturedBody!);
        var root = doc.RootElement;
        Assert.Equal("Gym Assist <onboarding@resend.dev>", root.GetProperty("from").GetString());
        Assert.Equal("owner@gym.test", root.GetProperty("to")[0].GetString());
        Assert.Equal("Verifica tu correo - Gym Assist", root.GetProperty("subject").GetString());
        Assert.Equal("<p>Hola</p>", root.GetProperty("html").GetString());
        Assert.Equal("Hola", root.GetProperty("text").GetString());
        Assert.Equal("soporte@gymassist.online", root.GetProperty("reply_to").GetString());
    }

    [Fact]
    public async Task ResendEmailSender_retries_on_429_and_5xx_then_succeeds()
    {
        var attempts = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            attempts++;
            if (attempts == 1)
            {
                var rateLimited = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent("""{"message":"Too many requests"}""")
                };
                rateLimited.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(10));
                return Task.FromResult(rateLimited);
            }

            if (attempts == 2)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent("""{"message":"Temporary outage"}""")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"email_after_retry"}""")
            });
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.resend.com/") };
        var options = Options.Create(new EmailOptions
        {
            ApiKey = "re_test_retry",
            MaxRetries = 2
        });

        var sender = new ResendEmailSender(
            httpClient,
            options,
            NullLogger<ResendEmailSender>.Instance,
            TimeProvider.System);

        await sender.SendAsync(new EmailMessage("owner@gym.test", "Asunto", "<p>Cuerpo</p>", "Cuerpo"));
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ResendEmailSender_does_not_retry_on_non_429_client_error()
    {
        var attempts = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            attempts++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
            {
                Content = new StringContent("""{"statusCode":422,"message":"Invalid from address"}""")
            });
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.resend.com/") };
        var options = Options.Create(new EmailOptions
        {
            ApiKey = "re_test_422",
            MaxRetries = 2
        });

        var sender = new ResendEmailSender(
            httpClient,
            options,
            NullLogger<ResendEmailSender>.Instance,
            TimeProvider.System);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync(new EmailMessage("owner@gym.test", "Asunto", "<p>Cuerpo</p>")));

        Assert.Equal(1, attempts);
        Assert.Contains("422", ex.Message);
    }

    [Fact]
    public void GymWelcomeVerification_template_includes_4_digit_code_system_link_and_escapes_html()
    {
        var rendered = GymEmailTemplates.BuildGymWelcomeVerification(
            gymName: "Johan Gym <script>alert(1)</script>",
            ownerName: "Johan & Equipo",
            gymCode: "7081",
            verificationUrl: "https://gymassist.online/app/?verify=tok123",
            dashboardUrl: "https://gymassist.online/app",
            gymCity: "Santa Marta");

        Assert.Contains("Verifica tu correo - Gym Assist", rendered.Subject);
        Assert.Contains("7081", rendered.HtmlBody);
        Assert.Contains("7081", rendered.TextBody);
        Assert.Contains("https://gymassist.online/app/?verify=tok123", rendered.HtmlBody);
        Assert.Contains("https://gymassist.online/app/?verify=tok123", rendered.TextBody);
        Assert.Contains("https://gymassist.online/app", rendered.HtmlBody);
        Assert.Contains("Santa Marta", rendered.HtmlBody);

        // Ninguna etiqueta inyectada por nombre de gimnasio o propietario puede quedar sin escapar.
        Assert.DoesNotContain("<script>", rendered.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", rendered.HtmlBody);
        Assert.Contains("Johan &amp; Equipo", rendered.HtmlBody);
    }

    [Fact]
    public void PasswordReset_MemberAccess_and_StaffWelcome_templates_preserve_links_and_codes()
    {
        var reset = GymEmailTemplates.BuildPasswordReset(
            recipientName: "Laura Pagada",
            resetUrl: "https://gymassist.online/app/?reset=rst999",
            gymName: "Johan Gym Summit",
            gymCode: "7081",
            isMember: true);

        Assert.Contains("https://gymassist.online/app/?reset=rst999", reset.HtmlBody);
        Assert.Contains("7081", reset.HtmlBody);
        Assert.Contains("1 hora", reset.HtmlBody);

        var memberAccess = GymEmailTemplates.BuildMemberAccessActivated(
            memberName: "Laura Pagada",
            gymName: "Johan Gym Summit",
            gymCode: "7081",
            loginUrl: "https://gymassist.online/app");

        Assert.Contains("7081", memberAccess.HtmlBody);
        Assert.Contains("Miembro", memberAccess.HtmlBody);
        Assert.Contains("https://gymassist.online/app", memberAccess.TextBody);

        var staffWelcome = GymEmailTemplates.BuildStaffWelcome(
            staffName: "Diego",
            roleLabelEs: "Entrenador",
            gymName: "Johan Gym Summit",
            loginUrl: "https://gymassist.online/app");

        Assert.Contains("Entrenador", staffWelcome.HtmlBody);
        Assert.Contains("Johan Gym Summit", staffWelcome.HtmlBody);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _handler(request, cancellationToken);
    }
}
