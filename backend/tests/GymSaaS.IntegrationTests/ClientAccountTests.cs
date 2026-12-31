using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El acceso del socio a la app: el codigo de 4 digitos del gimnasio, la cuenta que recepcion le
/// habilita desde su ficha, y sobre todo el limite entre roles.
/// <para>
/// Ese limite es lo mas importante de este archivo. Hasta que existio Role.Client, la politica
/// "TenantStaff" era <c>RequireAuthenticatedUser()</c>: cualquier cuenta autenticada del gimnasio
/// pasaba. El dia que un socio pudo autenticarse, esa politica habria dejado que leyera la lista
/// completa de socios, las finanzas y la nomina de su gimnasio. El resto de la suite prueba que un
/// gimnasio no ve los datos de otro; aqui se prueba que dentro del mismo gimnasio, un socio no ve
/// lo del personal.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ClientAccountTests
{
    /// <summary>
    /// Un GET por cada controlador de gestion. Si alguno deja de responder 403 a un socio, es que
    /// se le escapo la politica de autorizacion.
    /// </summary>
    private static readonly string[] StaffOnlyReads =
    {
        "/api/members",
        "/api/plans",
        "/api/finance/summary",
        "/api/products",
        "/api/classes",
        "/api/operations",
        "/api/staff",
        "/api/gym",
        "/api/billing",
        "/api/check-ins/recent"
    };

    private readonly ApiFixture _fixture;

    public ClientAccountTests(ApiFixture fixture) => _fixture = fixture;

    // ---- el codigo del gimnasio --------------------------------------------------------------

    [Fact]
    public async Task Registering_a_gym_assigns_it_a_four_digit_code()
    {
        using var gym = await _fixture.RegisterGymAsync("ConCodigo");

        var profile = await gym.GetAsync("/api/gym");
        var code = profile.GetProperty("code").GetString();

        Assert.NotNull(code);
        Assert.Equal(4, code!.Length);
        Assert.True(code.All(char.IsAsciiDigit), $"El codigo '{code}' deberia ser 4 digitos.");
    }

    [Fact]
    public async Task Two_gyms_never_share_a_code()
    {
        using var first = await _fixture.RegisterGymAsync("CodigoUno");
        using var second = await _fixture.RegisterGymAsync("CodigoDos");

        var firstCode = (await first.GetAsync("/api/gym")).GetProperty("code").GetString();
        var secondCode = (await second.GetAsync("/api/gym")).GetProperty("code").GetString();

        Assert.NotEqual(firstCode, secondCode);
    }

    [Fact]
    public async Task Validating_a_real_code_returns_the_gym_name_to_confirm()
    {
        using var gym = await _fixture.RegisterGymAsync("Confirmable");
        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString();

        using var anonymous = _fixture.CreateAnonymousClient();
        using var response = await anonymous.GetAsync($"/api/gym-codes/{code}");
        await response.ShouldBeSuccessAsync("validating a real gym code");

        var body = await response.ReadJsonAsync();
        Assert.True(body.GetProperty("isValid").GetBoolean());
        Assert.Contains("Confirmable", body.GetProperty("gymName").GetString());
    }

    [Theory]
    [InlineData("0000")]  // no existe
    [InlineData("12345")] // demasiado largo
    [InlineData("12")]    // demasiado corto
    [InlineData("ABCD")]  // no numerico
    public async Task An_unusable_code_reveals_nothing(string code)
    {
        using var anonymous = _fixture.CreateAnonymousClient();
        using var response = await anonymous.GetAsync($"/api/gym-codes/{code}");

        // Siempre 200 con isValid=false, nunca un 404 ni un mensaje distinto: la respuesta no
        // debe permitir distinguir "mal escrito" de "no existe".
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.False(body.GetProperty("isValid").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("gymName").ValueKind);
    }

    // ---- el limite entre roles ---------------------------------------------------------------

    [Fact]
    public async Task A_member_token_cannot_read_anything_of_the_staff()
    {
        using var gym = await _fixture.RegisterGymAsync("Limite");
        using var member = await CreateMemberAccountAsync(gym);

        var reachable = new List<string>();
        foreach (var url in StaffOnlyReads)
        {
            using var response = await member.GetAsync(url);
            if (response.StatusCode != HttpStatusCode.Forbidden)
            {
                reachable.Add($"{url} -> {(int)response.StatusCode} {response.StatusCode}");
            }
        }

        Assert.True(
            reachable.Count == 0,
            "Un socio autenticado alcanzo endpoints del personal. La politica TenantStaff tiene que "
            + "exigir rol, no solo estar autenticado:\n  " + string.Join("\n  ", reachable));
    }

    [Fact]
    public async Task A_member_token_cannot_write_either()
    {
        using var gym = await _fixture.RegisterGymAsync("LimiteEscritura");
        using var member = await CreateMemberAccountAsync(gym);

        using var created = await member.PostAsJsonAsync(
            "/api/members",
            new { fullName = "Colado", email = $"{Guid.NewGuid():N}@intruso.test", planName = "Mensual" },
            Json.Options);

        Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);
    }

    [Fact]
    public async Task Staff_cannot_read_the_member_area()
    {
        // El limite corta en los dos sentidos: /api/me solo tiene sentido para quien tiene ficha.
        using var gym = await _fixture.RegisterGymAsync("PersonalSinFicha");

        using var response = await gym.TryGetAsync("/api/me/summary");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_member_only_ever_sees_their_own_record()
    {
        using var gym = await _fixture.RegisterGymAsync("SoloLoSuyo");
        var otherMemberId = await gym.CreateMemberAsync("Otra Persona");
        using var member = await CreateMemberAccountAsync(gym, "Socio Propio");

        using var response = await member.GetAsync("/api/me/summary");
        await response.ShouldBeSuccessAsync("reading own summary");

        var body = await response.ReadJsonAsync();
        Assert.Equal("Socio Propio", body.GetProperty("fullName").GetString());
        Assert.NotEqual(otherMemberId, body.GetGuid("memberId"));
    }

    // ---- el login del socio ------------------------------------------------------------------

    [Fact]
    public async Task A_member_cannot_log_in_without_the_gym_code()
    {
        using var gym = await _fixture.RegisterGymAsync("SinCodigo");
        var (email, password, _) = await GrantAccessAsync(gym, "Socio Sin Codigo");

        using var anonymous = _fixture.CreateAnonymousClient();
        using var response = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password }, Json.Options);

        // Sin esto, el paso del codigo en la interfaz seria decorativo: bastaria con llamar a la
        // API sin el.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_member_cannot_log_in_with_another_gyms_code()
    {
        using var gym = await _fixture.RegisterGymAsync("CodigoPropio");
        using var otherGym = await _fixture.RegisterGymAsync("CodigoAjeno");
        var otherCode = (await otherGym.GetAsync("/api/gym")).GetProperty("code").GetString();
        var (email, password, _) = await GrantAccessAsync(gym, "Socio Confundido");

        using var anonymous = _fixture.CreateAnonymousClient();
        using var response = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password, gymCode = otherCode }, Json.Options);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Staff_still_log_in_without_any_code()
    {
        using var gym = await _fixture.RegisterGymAsync("PersonalComoSiempre");

        using var anonymous = _fixture.CreateAnonymousClient();
        using var response = await anonymous.PostAsJsonAsync(
            "/api/auth/login",
            new { email = gym.OwnerEmail, password = gym.OwnerPassword },
            Json.Options);

        await response.ShouldBeSuccessAsync("staff login with no gym code");
    }

    // ---- habilitar el acceso -----------------------------------------------------------------

    [Fact]
    public async Task A_member_with_no_email_cannot_be_given_access()
    {
        using var gym = await _fixture.RegisterGymAsync("SinCorreo");

        var member = await gym.PostAsync("/api/members", new
        {
            fullName = "Socio Sin Correo",
            phone = "3001234567",
            planName = "Mensual",
            subscriptionValue = 100_000m,
            startDate = GymDay.Today
        });

        using var response = await gym.TryPostAsync(
            $"/api/members/{member.GetGuid("memberId")}/access",
            new { password = "AlgunaClave123!" });

        // El correo es con lo que entra: sin el no hay cuenta que crear.
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Granting_access_twice_resets_the_password_instead_of_failing()
    {
        using var gym = await _fixture.RegisterGymAsync("Reestablecer");
        var (email, _, memberId) = await GrantAccessAsync(gym, "Socio Olvidadizo");

        // Es la unica via para el socio que olvido su contrasena: los correos de recuperacion
        // todavia no se entregan.
        using var second = await gym.TryPostAsync(
            $"/api/members/{memberId}/access", new { password = "ClaveNueva123!" });
        await second.ShouldBeSuccessAsync("re-issuing access");

        var body = await second.ReadJsonAsync();
        Assert.False(body.GetProperty("created").GetBoolean());

        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString();
        using var anonymous = _fixture.CreateAnonymousClient();
        using var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = "ClaveNueva123!", gymCode = code },
            Json.Options);

        await login.ShouldBeSuccessAsync("logging in with the re-issued password");
    }

    [Fact]
    public async Task A_member_account_is_not_listed_as_staff()
    {
        using var gym = await _fixture.RegisterGymAsync("UsuariosLimpio");
        var (email, _, _) = await GrantAccessAsync(gym, "Socio Invisible");

        var staff = await gym.GetAsync("/api/staff");
        var emails = staff.EnumerateArray()
            .Select(item => item.GetProperty("email").GetString())
            .ToList();

        // Comparten tabla, no pantalla: si el socio apareciera aqui, la pantalla de Usuarios
        // acabaria listando a todo el gimnasio y ofreciendo desactivarlos desde ahi.
        Assert.DoesNotContain(email, emails);
    }

    [Fact]
    public async Task The_staff_screen_refuses_to_create_a_client_role()
    {
        using var gym = await _fixture.RegisterGymAsync("SinClientesEnUsuarios");

        using var response = await gym.TryPostAsync("/api/staff", new
        {
            name = "Socio Por La Puerta De Atras",
            email = $"{Guid.NewGuid():N}@staff.test",
            role = "client",
            password = "StaffPassword123!"
        });

        // Creada desde ahi, la cuenta quedaria sin MemberId: alguien que entra a la app y no tiene
        // ninguna ficha que mostrar.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_staff_screen_refuses_the_client_role_given_as_a_number()
    {
        using var gym = await _fixture.RegisterGymAsync("SinClientesNumericos");

        using var response = await gym.TryPostAsync("/api/staff", new
        {
            name = "Socio Numerico",
            email = $"{Guid.NewGuid():N}@staff.test",
            // Enum.TryParse tambien acepta el valor numerico del enum, asi que filtrar por el
            // texto "client" no habria bastado.
            role = "4",
            password = "StaffPassword123!"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- helpers -----------------------------------------------------------------------------

    /// <summary>Crea un socio, le habilita la app y devuelve un cliente HTTP con su token.</summary>
    private async Task<HttpClient> CreateMemberAccountAsync(GymSession gym, string name = "Socio De Prueba")
    {
        var (email, password, _) = await GrantAccessAsync(gym, name);
        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString();

        using var anonymous = _fixture.CreateAnonymousClient();
        using var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password, gymCode = code }, Json.Options);

        await login.ShouldBeSuccessAsync($"logging in member '{name}'");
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
