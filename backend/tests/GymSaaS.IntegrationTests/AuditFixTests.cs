using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Los arreglos de la auditoria de agosto de 2026. Cada uno de estos tests se vio fallar contra el
/// codigo anterior antes de escribir el arreglo — que es la unica razon por la que valen algo: la
/// suite llevaba 219 en verde mientras el fallo de la renovacion anticipada estaba vivo, porque
/// solo ejercitaba la rama del pago tardio.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AuditFixTests
{
    private readonly ApiFixture _fixture;

    public AuditFixTests(ApiFixture fixture) => _fixture = fixture;

    /// <summary>
    /// Dar de baja a un socio no cerraba su cuenta de la app. StaffController.Toggle excluye a
    /// Role.Client a proposito, asi que no existia ningun camino en el backend que pusiera
    /// IsActive = false en una cuenta de socio: seguia entrando y viendo sus rutinas para siempre,
    /// y la unica cura era SQL a mano.
    /// </summary>
    [Fact]
    public async Task Deleting_a_member_closes_their_app_account()
    {
        using var gym = await _fixture.RegisterGymAsync("Bajas");
        var (email, password, memberId) = await GrantAccessAsync(gym, "Sara Saliente");
        var gymCode = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString();

        // El token que el socio ya tiene en el telefono, obtenido antes de la baja.
        using var phone = await LoginAsync(email, password, gymCode);
        using var before = await phone.GetAsync("/api/me/summary");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        using var deleted = await gym.TryDeleteAsync($"/api/members/{memberId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        // El token que ya estaba emitido deja de servir...
        using var after = await phone.GetAsync("/api/me/routines");
        Assert.NotEqual(HttpStatusCode.OK, after.StatusCode);

        // ...y tampoco puede volver a entrar.
        using var anonymous = _fixture.CreateAnonymousClient();
        using var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password, gymCode }, Json.Options);
        Assert.NotEqual(HttpStatusCode.OK, login.StatusCode);
    }

    /// <summary>
    /// Un 2027 tecleado por error dejaba StartDate en el futuro, y IsCurrentlyActive exige
    /// StartDate &lt;= hoy: el socio quedaba rechazado en la puerta justo despues de pagar.
    /// </summary>
    [Fact]
    public async Task A_payment_dated_in_the_future_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas futuras");
        await gym.CreatePlanAsync("Mensual", price: 80_000m, durationDays: 30);
        var memberId = await gym.CreateMemberAsync("Tito Tecleo", "Mensual", 80_000m);

        using var response = await gym.TryPostAsync("/api/finance/payments", new
        {
            memberId,
            amount = 80_000m,
            paymentMethod = "Efectivo",
            paidAt = GymDay.Today.AddYears(1)
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Registrar hoy una medicion del mes pasado — que es exactamente para lo que existe el campo
    /// Fecha — reescribia los datos actuales del socio con los viejos. La grafica seguia bien
    /// porque el registro lleva su fecha; la ficha quedaba mal, y las dos se contradecian.
    /// </summary>
    [Fact]
    public async Task A_backdated_measurement_does_not_overwrite_the_current_metrics()
    {
        using var gym = await _fixture.RegisterGymAsync("Mediciones");
        await gym.CreatePlanAsync("Mensual", price: 80_000m, durationDays: 30);
        var memberId = await gym.CreateMemberAsync("Bruno Bascula", "Mensual", 80_000m);

        var today = GymDay.Today;

        // La medicion de hoy: 80 kg.
        await gym.PostAsync("/api/progress/records", new { memberId, date = today, weightKg = 80m });

        // Y ahora el papeleo atrasado: la del mes pasado, cuando pesaba 95.
        await gym.PostAsync("/api/progress/records", new
        {
            memberId,
            date = today.AddDays(-30),
            weightKg = 95m
        });

        var members = await gym.GetAsync("/api/members");
        var member = members.EnumerateArray().Single(item => item.GetGuid("memberId") == memberId);
        var currentWeight = member.GetProperty("bodyMetrics").GetProperty("weightKg").GetDecimal();

        Assert.Equal(80m, currentWeight);
    }

    // ---- helpers -----------------------------------------------------------------------------

    private async Task<HttpClient> LoginAsync(string email, string password, string? gymCode)
    {
        using var anonymous = _fixture.CreateAnonymousClient();
        using var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password, gymCode }, Json.Options);

        await login.ShouldBeSuccessAsync($"logging in '{email}'");
        var token = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        var client = _fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<(string Email, string Password, Guid MemberId)> GrantAccessAsync(
        GymSession gym,
        string name)
    {
        var email = $"{Guid.NewGuid():N}@socios.test";
        const string password = "SocioPassword123!";

        var member = await gym.PostAsync("/api/members", new
        {
            fullName = name,
            email,
            phone = "3001234567",
            gender = "F",
            age = 30,
            planName = "Mensual",
            subscriptionValue = 100_000m,
            startDate = GymDay.Today
        });

        var memberId = member.GetGuid("memberId");
        await gym.PostAsync($"/api/members/{memberId}/access", new { password });

        return (email, password, memberId);
    }
}
