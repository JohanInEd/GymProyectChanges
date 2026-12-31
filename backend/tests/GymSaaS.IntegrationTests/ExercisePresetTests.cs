using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GymSaaS.Domain.Common;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El catalogo sugerido de ejercicios: las fichas que existen en cualquier gimnasio, para que una
/// biblioteca nueva no empiece en cero.
/// <para>
/// Lo que se prueba aqui es lo que se decidio y no se ve en el codigo: que importar <b>copia</b> a la
/// biblioteca del gimnasio (no comparte filas entre gimnasios), que lo repetido se omite en lugar de
/// sobrescribirse — el patron que ya destruyo datos una vez con el SKU del inventario — y que estos
/// ejercicios entran a proposito sin imagen, que es la unica excepcion a una regla que en el resto del
/// controlador es obligatoria.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ExercisePresetTests
{
    private readonly ApiFixture _fixture;

    public ExercisePresetTests(ApiFixture fixture) => _fixture = fixture;

    private static string KeyOf(string name) =>
        ExercisePresets.All.Single(preset => preset.Name == name).Key;

    [Fact]
    public async Task The_catalogue_is_offered_to_a_brand_new_gym()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoNuevo");

        var presets = await gym.GetAsync("/api/exercises/presets");
        var items = presets.EnumerateArray().ToList();

        Assert.Equal(ExercisePresets.All.Count, items.Count);
        Assert.All(items, item => Assert.False(item.GetProperty("alreadyInLibrary").GetBoolean()));
    }

    [Fact]
    public async Task Importing_copies_the_ficha_into_the_gyms_own_library()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoImporta");
        var key = KeyOf("Sentadilla con barra");

        var result = await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { key } });

        Assert.Equal(1, result.GetProperty("imported").GetInt32());
        Assert.Equal(0, result.GetProperty("skipped").GetInt32());

        var library = await gym.GetAsync("/api/exercises");
        var exercise = library.EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Sentadilla con barra");

        // Las instrucciones y los errores comunes vienen escritos: es lo que hace util el catalogo
        // frente a crear el ejercicio con solo el nombre.
        Assert.Equal("Pierna", exercise.GetProperty("primaryMuscleGroup").GetString());
        Assert.False(string.IsNullOrWhiteSpace(exercise.GetProperty("instructions").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(exercise.GetProperty("commonMistakes").GetString()));
        Assert.Contains(
            "Gluteo",
            exercise.GetProperty("secondaryMuscleGroups").EnumerateArray().Select(g => g.GetString()));
    }

    [Fact]
    public async Task An_imported_exercise_has_no_image_yet()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoSinFoto");
        var key = KeyOf("Plancha abdominal");

        await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { key } });

        var exercise = (await gym.GetAsync("/api/exercises"))
            .EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Plancha abdominal");

        // Los importados entran sin imagen: no hay ninguna foto honesta que traer en un catalogo
        // generico, y meter la misma de relleno en todos es lo que HU-10 evitaba. La pantalla lo marca
        // como "Sin foto". Crear uno a mano sin imagen tambien vale ahora (se sube despues); esa via la
        // cubre ExerciseLibraryTests.An_exercise_can_be_created_without_an_image.
        Assert.Equal(JsonValueKind.Null, exercise.GetProperty("imageUrl").ValueKind);
    }

    [Fact]
    public async Task Importing_twice_omits_what_is_already_there_instead_of_overwriting_it()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoDosVeces");
        var key = KeyOf("Dominadas");

        await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { key } });

        // Se edita para que la segunda importacion tenga algo que perder si sobrescribiera.
        var mine = (await gym.GetAsync("/api/exercises"))
            .EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Dominadas");

        using var edit = TrainingMedia.ExerciseForm("Dominadas");
        edit.Add(new StringContent("Con lastre de 10 kg desde la cuarta semana."), "Instructions");
        using var edited = await gym.TryPutFormAsync($"/api/exercises/{mine.GetGuid("id")}", edit);
        await edited.ShouldBeSuccessAsync("editing an imported exercise");

        var second = await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { key } });

        Assert.Equal(0, second.GetProperty("imported").GetInt32());
        Assert.Equal(1, second.GetProperty("skipped").GetInt32());
        Assert.Contains(
            "Dominadas",
            second.GetProperty("skippedNames").EnumerateArray().Select(n => n.GetString()));

        var library = (await gym.GetAsync("/api/exercises")).EnumerateArray()
            .Where(e => e.GetProperty("name").GetString() == "Dominadas")
            .ToList();

        Assert.Single(library);
        // Lo que el gimnasio escribio sigue ahi. Sobrescribir en silencio es el patron que ya costo
        // datos una vez en este proyecto (ver el arreglo del SKU duplicado).
        Assert.Contains("lastre", library[0].GetProperty("instructions").GetString()!);
        // Y la imagen que se subio al editar tampoco se pierde.
        Assert.NotEqual(JsonValueKind.Null, library[0].GetProperty("imageUrl").ValueKind);
    }

    [Fact]
    public async Task The_catalogue_marks_what_the_gym_already_has()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoMarcado");
        var key = KeyOf("Burpees");

        await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { key } });

        var presets = await gym.GetAsync("/api/exercises/presets");
        var burpees = presets.EnumerateArray().Single(p => p.GetProperty("key").GetString() == key);

        Assert.True(burpees.GetProperty("alreadyInLibrary").GetBoolean());
        Assert.Contains(
            presets.EnumerateArray(),
            p => !p.GetProperty("alreadyInLibrary").GetBoolean());
    }

    [Fact]
    public async Task An_exercise_created_by_hand_with_the_same_name_is_also_respected()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoMismoNombre");

        // Mayusculas distintas: el nombre es unico por gimnasio y se compara sin distinguirlas, asi que
        // sin la comparacion insensible la importacion fallaria con un error de indice en la cara.
        await gym.CreateExerciseAsync("crunch ABDOMINAL", "Core");

        var result = await gym.PostAsync(
            "/api/exercises/presets/import", new { keys = new[] { KeyOf("Crunch abdominal") } });

        Assert.Equal(0, result.GetProperty("imported").GetInt32());
        Assert.Equal(1, result.GetProperty("skipped").GetInt32());
    }

    [Fact]
    public async Task An_imported_exercise_links_to_a_machine_the_gym_already_registered()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoConMaquina");
        await gym.CreateMachineAsync("Prensa de piernas", "MAQ-PRENSA", zone: "Piernas");

        var result = await gym.PostAsync(
            "/api/exercises/presets/import", new { keys = new[] { KeyOf("Prensa de piernas") } });

        Assert.Equal(1, result.GetProperty("machinesLinked").GetInt32());

        var exercise = (await gym.GetAsync("/api/exercises"))
            .EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Prensa de piernas");

        var machine = exercise.GetProperty("machines").EnumerateArray().Single();
        Assert.Equal("Prensa de piernas", machine.GetProperty("name").GetString());
        Assert.Equal("Piernas", machine.GetProperty("zone").GetString());
        Assert.True(machine.GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task A_machine_is_never_invented_when_the_gym_does_not_have_it()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoSinMaquina");

        var result = await gym.PostAsync(
            "/api/exercises/presets/import", new { keys = new[] { KeyOf("Prensa de piernas") } });

        Assert.Equal(1, result.GetProperty("imported").GetInt32());
        Assert.Equal(0, result.GetProperty("machinesLinked").GetInt32());

        // El inventario dice que hay en la sala; un catalogo generico no puede saberlo, asi que el
        // ejercicio entra sin maquina y sigue estando disponible.
        var exercise = (await gym.GetAsync("/api/exercises"))
            .EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Prensa de piernas");

        Assert.Empty(exercise.GetProperty("machines").EnumerateArray());
        Assert.True(exercise.GetProperty("machineAvailable").GetBoolean());
        Assert.Empty((await gym.GetAsync("/api/machines")).EnumerateArray());
    }

    [Fact]
    public async Task The_catalogue_says_beforehand_whether_the_machine_will_be_linked()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoAvisaMaquina");
        await gym.CreateMachineAsync("Caminadora", "MAQ-CAM", zone: "Cardio");

        var presets = await gym.GetAsync("/api/exercises/presets");
        var byKey = presets.EnumerateArray().ToDictionary(p => p.GetProperty("key").GetString()!);

        Assert.True(byKey[KeyOf("Caminadora")].GetProperty("machineAvailableInGym").GetBoolean());
        Assert.False(byKey[KeyOf("Prensa de piernas")].GetProperty("machineAvailableInGym").GetBoolean());
    }

    [Fact]
    public async Task Each_gym_imports_into_its_own_library()
    {
        using var alfa = await _fixture.RegisterGymAsync("CatalogoAlfa");
        using var beta = await _fixture.RegisterGymAsync("CatalogoBeta");

        await alfa.PostAsync("/api/exercises/presets/import", new { keys = new[] { KeyOf("Zancadas con mancuernas") } });

        // Copia, no fila compartida: el catalogo no es una biblioteca global (Exercise.TenantId es
        // obligatorio y filtrado, porque no hay ningun super admin que pudiera administrarla).
        Assert.Empty((await beta.GetAsync("/api/exercises")).EnumerateArray());
        Assert.Single((await alfa.GetAsync("/api/exercises")).EnumerateArray());

        // Y beta puede importar el mismo sin chocar: la unicidad del nombre es por gimnasio.
        var result = await beta.PostAsync(
            "/api/exercises/presets/import", new { keys = new[] { KeyOf("Zancadas con mancuernas") } });

        Assert.Equal(1, result.GetProperty("imported").GetInt32());
    }

    [Fact]
    public async Task An_unknown_key_is_ignored_and_an_empty_list_is_refused()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoClaves");

        using var empty = await gym.TryPostAsync("/api/exercises/presets/import", new { keys = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        using var unknown = await gym.TryPostAsync(
            "/api/exercises/presets/import", new { keys = new[] { "no-existe" } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        // Una clave buena entre malas si importa: quien llama no tiene por que saber que el catalogo
        // cambio de nombre a una ficha.
        var mixed = await gym.PostAsync(
            "/api/exercises/presets/import", new { keys = new[] { "no-existe", KeyOf("Flexiones de pecho") } });

        Assert.Equal(1, mixed.GetProperty("imported").GetInt32());
    }

    [Fact]
    public async Task Reception_cannot_import_the_catalogue()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoRecepcion");

        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");
        using var response = await reception.PostAsJsonAsync(
            "/api/exercises/presets/import",
            new { keys = new[] { KeyOf("Flexiones de pecho") } },
            Json.Options);

        // Escribir la biblioteca es TrainingAuthor, importar tambien: es la misma accion con otro
        // origen. Leer el catalogo si puede (TrainingRead), como el resto de la biblioteca.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var read = await reception.GetAsync("/api/exercises/presets");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    [Fact]
    public async Task A_trainer_can_import_the_catalogue()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoEntrenador");

        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");
        using var response = await trainer.PostAsJsonAsync(
            "/api/exercises/presets/import",
            new { keys = new[] { KeyOf("Curl de biceps con barra") } },
            Json.Options);

        await response.ShouldBeSuccessAsync("a trainer importing the catalogue");
        Assert.Equal(1, (await response.ReadJsonAsync()).GetProperty("imported").GetInt32());
    }

    [Fact]
    public async Task An_imported_exercise_can_be_prescribed_right_away()
    {
        using var gym = await _fixture.RegisterGymAsync("CatalogoAsignable");
        var memberId = await gym.CreateMemberAsync("Socio del Catalogo");

        var imported = await gym.PostAsync(
            "/api/exercises/presets/import", new { keys = new[] { KeyOf("Press de banca con barra") } });

        var exerciseId = imported.GetProperty("exercises").EnumerateArray().Single().GetGuid("id");

        // El punto de todo esto: la biblioteca deja de estar vacia y el entrenador puede armar una
        // rutina el primer dia, sin foto todavia.
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = new[] { new { exerciseId, sets = 4, reps = "8-10", restSeconds = 90 } }
        });

        var line = routine.GetProperty("exercises").EnumerateArray().Single();
        Assert.Equal("Press de banca con barra", line.GetProperty("exerciseName").GetString());
        Assert.Equal(JsonValueKind.Null, line.GetProperty("imageUrl").ValueKind);
    }
}
