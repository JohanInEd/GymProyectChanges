using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Quien programa las clases: el propietario y la administracion. El entrenador y recepcion las
/// consultan y reservan cupos, pero no crean ni borran clases ni tocan el catalogo de Configuracion.
/// <para>
/// La pantalla ya escondia "Programar clase" a recepcion; lo que se prueba aqui es que el servidor
/// tambien lo niegue, porque antes cualquier rol del personal podia hacerlo llamando a la API.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ClassPermissionTests
{
    private readonly ApiFixture _fixture;

    public ClassPermissionTests(ApiFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData("trainer")]
    [InlineData("reception")]
    public async Task Trainers_and_reception_cannot_schedule_delete_or_edit_the_catalog(string role)
    {
        using var gym = await _fixture.RegisterGymAsync($"ClasesSoloAdmin{role}");
        var classId = await gym.CreateClassAsync("Spinning");
        var templateId = await gym.CreateClassTemplateAsync("Pilates");
        using var staff = await TrainingFixtures.StaffClientAsync(_fixture, gym, role);

        var attempts = new (string What, Func<Task<HttpResponseMessage>> Call)[]
        {
            ("create class", () => staff.PostAsJsonAsync("/api/classes", ClassBody("Clase nueva"), Json.Options)),
            ("delete class", () => staff.DeleteAsync($"/api/classes/{classId}")),
            ("save template", () => staff.PostAsJsonAsync("/api/classes/templates", new { name = "Boxeo", duration = 60, capacity = 10 }, Json.Options)),
            ("delete template", () => staff.DeleteAsync($"/api/classes/templates/{templateId}")),
        };

        foreach (var (what, call) in attempts)
        {
            using var response = await call();
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{role} could {what}: got {response.StatusCode}");
        }

        // Nada cambio: la clase y el catalogo siguen como estaban.
        Assert.Equal(new[] { classId }, (await gym.GetAsync("/api/classes")).Ids());
        Assert.Equal(new[] { templateId }, (await gym.GetAsync("/api/classes/templates")).Ids());
    }

    [Theory]
    [InlineData("trainer")]
    [InlineData("reception")]
    public async Task Trainers_and_reception_still_see_the_schedule_and_the_catalog(string role)
    {
        using var gym = await _fixture.RegisterGymAsync($"ClasesLectura{role}");
        var classId = await gym.CreateClassAsync("Funcional");
        var templateId = await gym.CreateClassTemplateAsync("Zumba");
        using var staff = await TrainingFixtures.StaffClientAsync(_fixture, gym, role);

        using var classes = await staff.GetAsync("/api/classes");
        await classes.ShouldBeSuccessAsync($"{role} listing classes");
        Assert.Contains(classId, (await classes.ReadJsonAsync()).Ids());

        using var templates = await staff.GetAsync("/api/classes/templates");
        await templates.ShouldBeSuccessAsync($"{role} listing the catalog");
        Assert.Contains(templateId, (await templates.ReadJsonAsync()).Ids());
    }

    [Fact]
    public async Task An_admin_schedules_and_deletes_classes()
    {
        using var gym = await _fixture.RegisterGymAsync("ClasesAdministrador");
        using var admin = await TrainingFixtures.StaffClientAsync(_fixture, gym, "admin");

        using var created = await admin.PostAsJsonAsync("/api/classes", ClassBody("Clase del admin"), Json.Options);
        await created.ShouldBeSuccessAsync("an admin creating a class");
        var classId = (await created.ReadJsonAsync()).GetGuid("id");

        using var deleted = await admin.DeleteAsync($"/api/classes/{classId}");
        await deleted.ShouldBeSuccessAsync("an admin deleting a class");

        Assert.DoesNotContain(classId, (await gym.GetAsync("/api/classes")).Ids());
    }

    [Fact]
    public async Task A_class_with_bookings_can_be_deleted()
    {
        // Las reservas caen con la clase (cascada en la base de datos); lo que importa es que tenerlas
        // no bloquee el borrado.
        using var gym = await _fixture.RegisterGymAsync("ClasesBorrarConReservas");
        var classId = await gym.CreateClassAsync("Crossfit");
        var memberId = await gym.CreateMemberAsync("Socio Reservado");
        await gym.PostAsync("/api/classes/reservations", new { classId, memberId });

        using var deleted = await gym.TryDeleteAsync($"/api/classes/{classId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        Assert.DoesNotContain(classId, (await gym.GetAsync("/api/classes")).Ids());
    }

    private static object ClassBody(string name) => new
    {
        name,
        coach = "Entrenador",
        date = GymDay.Today.AddDays(1),
        time = "07:00",
        duration = 45,
        capacity = 10,
        room = "Salon 2"
    };
}
