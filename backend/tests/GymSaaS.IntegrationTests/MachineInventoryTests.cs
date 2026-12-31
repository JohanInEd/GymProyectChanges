using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El inventario de maquinas (modulo 5 de la especificacion). Cubre las tres cosas que se decidieron
/// al construirlo y que no son evidentes leyendo el codigo: que el codigo interno es unico por
/// gimnasio y no por plataforma, que la baja es logica (y por que tuvo que dejar de ser fisica), y
/// que Operaciones y Maquinas escriben la misma fila.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class MachineInventoryTests
{
    private readonly ApiFixture _fixture;

    public MachineInventoryTests(ApiFixture fixture) => _fixture = fixture;

    // ---- el codigo interno -------------------------------------------------------------------

    [Fact]
    public async Task A_machine_code_cannot_repeat_inside_the_gym()
    {
        using var gym = await _fixture.RegisterGymAsync("CodigoUnico");
        await gym.CreateMachineAsync("Prensa 45", "MAQ-014");

        using var response = await gym.TryPostAsync("/api/machines", new
        {
            name = "Otra prensa",
            internalCode = "MAQ-014",
            units = 1
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        // Y la maquina original sigue siendo la que era: el conflicto no puede haberla sobrescrito,
        // que es exactamente lo que el upsert por SKU del inventario hacia antes de arreglarse.
        var machines = await gym.GetAsync("/api/machines");
        var withCode = machines.EnumerateArray()
            .Where(m => m.GetProperty("internalCode").GetString() == "MAQ-014")
            .ToList();

        Assert.Single(withCode);
        Assert.Equal("Prensa 45", withCode[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Two_gyms_can_use_the_same_machine_code()
    {
        using var alfa = await _fixture.RegisterGymAsync("CodigoAlfa");
        using var beta = await _fixture.RegisterGymAsync("CodigoBeta");

        await alfa.CreateMachineAsync("Prensa Alfa", "MAQ-001");

        // La unicidad es por gimnasio: dos gimnasios distintos numeran sus maquinas como quieran.
        await beta.CreateMachineAsync("Prensa Beta", "MAQ-001");
    }

    [Fact]
    public async Task The_code_is_compared_ignoring_case_and_spaces()
    {
        using var gym = await _fixture.RegisterGymAsync("CodigoNormalizado");
        await gym.CreateMachineAsync("Polea alta", "MAQ-020");

        using var response = await gym.TryPostAsync("/api/machines", new
        {
            name = "Polea baja",
            internalCode = "  maq-020 ",
            units = 1
        });

        // Sin normalizar, "maq-020" crearia una segunda ficha de la misma maquina y el codigo
        // impreso en la etiqueta apuntaria a dos sitios.
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A_machine_keeps_its_own_code_when_it_is_edited()
    {
        using var gym = await _fixture.RegisterGymAsync("CodigoPropio");
        var machineId = await gym.CreateMachineAsync("Remo sentado", "MAQ-030");

        var updated = await gym.PostAsync("/api/machines", new
        {
            id = machineId,
            name = "Remo sentado bajo",
            internalCode = "MAQ-030",
            zone = "Espalda",
            units = 2
        });

        Assert.Equal("Remo sentado bajo", updated.GetProperty("name").GetString());
        Assert.Equal(2, updated.GetProperty("units").GetInt32());
    }

    [Fact]
    public async Task Several_machines_can_have_no_code_at_all()
    {
        using var gym = await _fixture.RegisterGymAsync("SinCodigo");

        // Los equipos dados de alta desde Operaciones no tienen codigo. Si el indice unico no
        // estuviera filtrado a las filas con codigo, el segundo chocaria con el primero por NULL.
        await gym.CreateMachineAsync("Colchoneta");
        await gym.CreateMachineAsync("Banda elastica");

        var machines = await gym.GetAsync("/api/machines");
        Assert.Equal(2, machines.EnumerateArray().Count(m => m.GetProperty("internalCode").ValueKind == JsonValueKind.Null));
    }

    // ---- la baja es logica -------------------------------------------------------------------

    [Fact]
    public async Task Retiring_a_machine_hides_it_without_deleting_the_row()
    {
        using var gym = await _fixture.RegisterGymAsync("BajaLogica");
        var machineId = await gym.CreateMachineAsync("Eliptica vieja", "MAQ-040");

        using var deleted = await gym.TryDeleteAsync($"/api/machines/{machineId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        // Fuera del inventario vigente...
        Assert.DoesNotContain(machineId, (await gym.GetAsync("/api/machines")).Ids());

        // ...y fuera tambien de la pantalla de Operaciones, que lista la misma tabla.
        var operations = await gym.GetAsync("/api/operations");
        Assert.DoesNotContain(machineId, operations.GetProperty("equipment").Ids());

        // Pero la fila sigue ahi, que es la diferencia con un DELETE.
        await using var dbContext = _fixture.Database.CreateInspectionContext();
        Assert.True(await dbContext.Equipment.IgnoreQueryFilters().AnyAsync(e => e.Id == machineId));

        // Y se puede volver a ver con el filtro explicito, que es lo unico que permite reactivarla.
        Assert.Contains(machineId, (await gym.GetAsync("/api/machines?includeInactive=true")).Ids());
    }

    [Fact]
    public async Task A_machine_used_by_an_exercise_can_still_be_retired()
    {
        using var gym = await _fixture.RegisterGymAsync("BajaEnUso");
        var machineId = await gym.CreateMachineAsync("Prensa en uso", "MAQ-050");
        await gym.CreateExerciseAsync("Prensa de piernas", "Pierna", new[] { machineId });

        // Este es el motivo por el que el borrado tuvo que dejar de ser fisico: la FK de
        // ExerciseMachines es Restrict, asi que un DELETE de verdad reventaria con 500 justo cuando
        // la maquina esta en uso, que es el caso normal.
        using var deleted = await gym.TryDeleteAsync($"/api/machines/{machineId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task Retiring_a_machine_from_the_operations_screen_is_also_logical()
    {
        using var gym = await _fixture.RegisterGymAsync("BajaOperaciones");
        var machineId = await gym.CreateMachineAsync("Caminadora 04", "MAQ-060");
        await gym.CreateExerciseAsync("Trote continuo", "FullBody", new[] { machineId });

        using var deleted = await gym.TryDeleteAsync($"/api/operations/equipment/{machineId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        await using var dbContext = _fixture.Database.CreateInspectionContext();
        Assert.True(await dbContext.Equipment.IgnoreQueryFilters().AnyAsync(e => e.Id == machineId));
    }

    [Fact]
    public async Task Saving_a_retired_machine_brings_it_back()
    {
        using var gym = await _fixture.RegisterGymAsync("Reactivar");
        var machineId = await gym.CreateMachineAsync("Banco plano", "MAQ-070");
        await gym.TryDeleteAsync($"/api/machines/{machineId}");

        var revived = await gym.PostAsync("/api/machines", new
        {
            id = machineId,
            name = "Banco plano",
            internalCode = "MAQ-070",
            units = 1,
            status = "Operativo"
        });

        Assert.True(revived.GetProperty("active").GetBoolean());
        Assert.Contains(machineId, (await gym.GetAsync("/api/machines")).Ids());
    }

    // ---- una sola tabla ----------------------------------------------------------------------

    [Fact]
    public async Task The_operations_screen_and_the_machines_screen_are_the_same_row()
    {
        using var gym = await _fixture.RegisterGymAsync("UnaSolaTabla");

        // Un equipo dado de alta en Operaciones es una maquina del dominio de entrenamiento, sin
        // codigo ni zona todavia. Es toda la decision de extender Equipment en lugar de crear una
        // entidad nueva: si fueran dos tablas, esta prueba no podria existir.
        var equipmentId = await gym.CreateEquipmentAsync("Trotadora 01");
        var machines = await gym.GetAsync("/api/machines");
        Assert.Contains(equipmentId, machines.Ids());

        // Y el estado es uno solo: ponerla en mantenimiento desde Maquinas se ve en Operaciones.
        await gym.PutAsync($"/api/machines/{equipmentId}/status", new { status = "Mantenimiento" });

        var operations = await gym.GetAsync("/api/operations");
        var row = operations.GetProperty("equipment").EnumerateArray()
            .Single(e => e.GetGuid("id") == equipmentId);

        Assert.Equal("Mantenimiento", row.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_machine_in_maintenance_is_not_available()
    {
        using var gym = await _fixture.RegisterGymAsync("Mantenimiento");
        var machineId = await gym.CreateMachineAsync("Prensa 45", "MAQ-080");

        var before = await gym.GetAsync($"/api/machines/{machineId}");
        Assert.True(before.GetProperty("available").GetBoolean());

        await gym.PutAsync($"/api/machines/{machineId}/status", new { status = "Mantenimiento" });

        var after = await gym.GetAsync($"/api/machines/{machineId}");
        // Sigue vigente en el inventario pero no se puede usar: son dos cosas distintas, y HU-14
        // depende de la segunda.
        Assert.True(after.GetProperty("active").GetBoolean());
        Assert.False(after.GetProperty("available").GetBoolean());
    }

    // ---- validaciones ------------------------------------------------------------------------

    [Fact]
    public async Task An_unknown_status_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("EstadoInvalido");
        var machineId = await gym.CreateMachineAsync("Polea", "MAQ-090");

        using var response = await gym.TryPutAsync($"/api/machines/{machineId}/status", new { status = "Averiado" });

        // Un cuarto estado inventado se leeria como "no usable" en la rutina del socio sin que nadie
        // lo hubiera decidido.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1000)]
    public async Task Units_outside_the_range_are_rejected(int units)
    {
        using var gym = await _fixture.RegisterGymAsync($"Unidades{units}");

        using var response = await gym.TryPostAsync("/api/machines", new
        {
            name = "Mancuernas",
            units
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_machine_needs_a_name()
    {
        using var gym = await _fixture.RegisterGymAsync("SinNombre");

        using var response = await gym.TryPostAsync("/api/machines", new { name = "   ", units = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- aislamiento entre gimnasios ---------------------------------------------------------

    [Fact]
    public async Task Another_gyms_machine_is_invisible_even_knowing_its_id()
    {
        using var alfa = await _fixture.RegisterGymAsync("MaquinaAlfa");
        using var beta = await _fixture.RegisterGymAsync("MaquinaBeta");

        var machineId = await alfa.CreateMachineAsync("Prensa de Alfa", "MAQ-100");

        Assert.DoesNotContain(machineId, (await beta.GetAsync("/api/machines")).Ids());

        var attempts = new (string What, Func<Task<HttpResponseMessage>> Call)[]
        {
            ("read", () => beta.TryGetAsync($"/api/machines/{machineId}")),
            ("edit", () => beta.TryPostAsync("/api/machines", new { id = machineId, name = "Secuestrada", units = 1 })),
            ("status", () => beta.TryPutAsync($"/api/machines/{machineId}/status", new { status = "Fuera de servicio" })),
            ("retire", () => beta.TryDeleteAsync($"/api/machines/{machineId}"))
        };

        foreach (var (what, call) in attempts)
        {
            using var response = await call();
            Assert.True(
                response.StatusCode.IsBlocked(),
                $"Beta could '{what}' Alfa's machine: {(int)response.StatusCode} {response.StatusCode}");
        }

        // Y la ficha de Alfa quedo intacta.
        var alfaMachine = await alfa.GetAsync($"/api/machines/{machineId}");
        Assert.Equal("Prensa de Alfa", alfaMachine.GetProperty("name").GetString());
        Assert.Equal("Operativo", alfaMachine.GetProperty("status").GetString());
    }

    // ---- la matriz de permisos 2.2 -----------------------------------------------------------

    [Fact]
    public async Task A_trainer_reads_the_inventory_but_cannot_change_it()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorMaquinas");
        var machineId = await gym.CreateMachineAsync("Prensa", "MAQ-110");
        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");

        // Maquinas: entrenador L, sin C, E ni X.
        using var read = await trainer.GetAsync("/api/machines");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        await AssertForbiddenWrites(trainer, machineId);
    }

    [Fact]
    public async Task Reception_reads_the_inventory_but_cannot_change_it()
    {
        using var gym = await _fixture.RegisterGymAsync("RecepcionMaquinas");
        var machineId = await gym.CreateMachineAsync("Polea", "MAQ-120");
        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");

        using var read = await reception.GetAsync("/api/machines");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        await AssertForbiddenWrites(reception, machineId);
    }

    [Fact]
    public async Task A_member_can_look_up_a_machine_but_never_change_it()
    {
        using var gym = await _fixture.RegisterGymAsync("SocioMaquinas");
        var machineId = await gym.CreateMachineAsync("Prensa 45", "MAQ-130", zone: "Piernas");
        using var member = await TrainingFixtures.MemberClientAsync(_fixture, gym);

        // HU-13: el socio necesita el nombre, el codigo y la zona desde su rutina.
        using var read = await member.GetAsync($"/api/machines/{machineId}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        var machine = await read.ReadJsonAsync();
        Assert.Equal("MAQ-130", machine.GetProperty("internalCode").GetString());
        Assert.Equal("Piernas", machine.GetProperty("zone").GetString());

        await AssertForbiddenWrites(member, machineId);
    }

    /// <summary>
    /// Que no pueda escribir el inventario. Se comprueban las tres escrituras y no solo una, porque
    /// las politicas se ponen por accion: olvidar el atributo en una sola dejaria ese hueco abierto.
    /// </summary>
    private static async Task AssertForbiddenWrites(HttpClient client, Guid machineId)
    {
        using var created = await client.PostAsJsonAsync(
            "/api/machines", new { name = "Maquina intrusa", units = 1 }, Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);

        using var status = await client.PutAsJsonAsync(
            $"/api/machines/{machineId}/status", new { status = "Mantenimiento" }, Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, status.StatusCode);

        using var deleted = await client.DeleteAsync($"/api/machines/{machineId}");
        Assert.Equal(HttpStatusCode.Forbidden, deleted.StatusCode);
    }
}
