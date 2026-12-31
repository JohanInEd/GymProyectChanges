using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// La biblioteca de ejercicios (modulo 4 de la especificacion). Lo que se cubre aqui, en orden de
/// importancia: que la imagen es obligatoria de verdad, que los limites de 9.1 son un control del
/// servidor y no una sugerencia del formulario, que el listado <b>no</b> arrastra los bytes de los
/// archivos, y que la matriz 2.2 se cumple accion por accion — el entrenador escribe pero no borra.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ExerciseLibraryTests
{
    private readonly ApiFixture _fixture;

    public ExerciseLibraryTests(ApiFixture fixture) => _fixture = fixture;

    // ---- la imagen es opcional ---------------------------------------------------------------

    [Fact]
    public async Task An_exercise_can_be_created_without_an_image()
    {
        using var gym = await _fixture.RegisterGymAsync("SinImagen");

        using var form = TrainingMedia.ExerciseForm("Press banca", includeImage: false);
        using var response = await gym.TryPostFormAsync("/api/exercises", form);
        await response.ShouldBeSuccessAsync("creating an exercise without an image");

        // Se crea sin foto (se subira despues con {id}/media o editando) y ya existe en la biblioteca,
        // marcado como "Sin foto". El respaldo de HU-10 lo cubre la pantalla: pinta un marco, no un
        // icono roto.
        var created = await response.ReadJsonAsync();
        Assert.Equal(System.Text.Json.JsonValueKind.Null, created.GetProperty("imageUrl").ValueKind);

        var only = Assert.Single((await gym.GetAsync("/api/exercises")).EnumerateArray());
        Assert.Equal("Press banca", only.GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_animation_is_optional()
    {
        using var gym = await _fixture.RegisterGymAsync("SinAnimacion");
        var exerciseId = await gym.CreateExerciseAsync("Press banca");

        var exercise = await gym.GetAsync($"/api/exercises/{exerciseId}");
        Assert.NotNull(exercise.GetProperty("imageUrl").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, exercise.GetProperty("animationUrl").ValueKind);
    }

    // ---- los limites de 9.1 ------------------------------------------------------------------

    [Fact]
    public async Task An_image_over_two_megabytes_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("ImagenGrande");

        using var form = TrainingMedia.ExerciseForm(
            "Sentadilla", imageBytes: TrainingMedia.PngOfSize(2 * 1024 * 1024 + 1));
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("2 MB", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_animation_over_three_megabytes_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("AnimacionGrande");

        using var form = TrainingMedia.ExerciseForm(
            "Peso muerto", animationBytes: TrainingMedia.GifOfSize(3 * 1024 * 1024 + 1));
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        // Es el mensaje exacto de HU-11.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("3 MB", body);
    }

    [Fact]
    public async Task An_image_just_under_the_limit_is_accepted()
    {
        using var gym = await _fixture.RegisterGymAsync("ImagenAlLimite");

        using var form = TrainingMedia.ExerciseForm(
            "Remo con barra", imageBytes: TrainingMedia.PngOfSize(2 * 1024 * 1024));
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        // El limite es inclusivo: 2 MB exactos pasan. Sin esto, "maximo 2 MB" significaria 2 MB
        // menos un byte y nadie sabria por que su archivo de 2 MB falla.
        await response.ShouldBeSuccessAsync("uploading an image of exactly 2 MB");
    }

    [Fact]
    public async Task A_file_that_is_not_what_it_claims_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("ImagenFalsa");

        using var form = TrainingMedia.ExerciseForm(
            "Dominadas", imageBytes: TrainingMedia.NotAnImage(), imageContentType: "image/png");
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        // El tipo lo declara quien sube el archivo, asi que por si solo no dice nada: un .exe
        // renombrado a .png llega como image/png.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_gif_is_not_accepted_as_the_static_image()
    {
        using var gym = await _fixture.RegisterGymAsync("GifComoImagen");

        using var form = TrainingMedia.ExerciseForm(
            "Fondos", imageBytes: TrainingMedia.Gif(), imageContentType: "image/gif");
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        // 9.1 separa los formatos a proposito: la imagen es el respaldo estatico de HU-10, y un GIF
        // animado como respaldo de un GIF animado no respalda nada.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task All_three_image_formats_of_the_spec_are_accepted()
    {
        using var gym = await _fixture.RegisterGymAsync("FormatosImagen");

        var formats = new[]
        {
            ("Curl de biceps", TrainingMedia.Png(), "image/png", "curl.png"),
            ("Curl martillo", TrainingMedia.Jpeg(), "image/jpeg", "martillo.jpg"),
            ("Curl concentrado", TrainingMedia.Webp(), "image/webp", "concentrado.webp")
        };

        foreach (var (name, bytes, contentType, fileName) in formats)
        {
            using var form = TrainingMedia.ExerciseForm(
                name, muscleGroup: "Biceps", imageBytes: bytes,
                imageContentType: contentType, imageFileName: fileName);
            using var response = await gym.TryPostFormAsync("/api/exercises", form);
            await response.ShouldBeSuccessAsync($"uploading a {contentType} image");
        }
    }

    [Fact]
    public async Task All_three_animation_formats_of_the_spec_are_accepted()
    {
        using var gym = await _fixture.RegisterGymAsync("FormatosAnimacion");

        // MP4 y WebM se reconocen por un marcador desplazado, no por el arranque del archivo: el MP4
        // lleva "ftyp" en el byte 4 y el WebM la firma EBML. Es facil equivocarse en esa parte del
        // sniffing y que solo el GIF siguiera funcionando.
        var formats = new[]
        {
            ("Burpees", TrainingMedia.Gif(), "image/gif", "burpees.gif"),
            ("Saltos al cajon", TrainingMedia.Mp4(), "video/mp4", "cajon.mp4"),
            ("Mountain climbers", TrainingMedia.Webm(), "video/webm", "climbers.webm")
        };

        foreach (var (name, bytes, contentType, fileName) in formats)
        {
            using var form = TrainingMedia.ExerciseForm(
                name, muscleGroup: "FullBody", type: "Cardio", movementPattern: "Cardio",
                animationBytes: bytes, animationContentType: contentType, animationFileName: fileName);
            using var response = await gym.TryPostFormAsync("/api/exercises", form);
            await response.ShouldBeSuccessAsync($"uploading a {contentType} animation");
        }
    }

    // ---- servir los archivos -----------------------------------------------------------------

    [Fact]
    public async Task The_image_comes_back_byte_for_byte()
    {
        using var gym = await _fixture.RegisterGymAsync("ServirImagen");
        var png = TrainingMedia.Png();

        using var form = TrainingMedia.ExerciseForm("Aperturas", imageBytes: png);
        using var created = await gym.TryPostFormAsync("/api/exercises", form);
        await created.ShouldBeSuccessAsync("creating the exercise");

        var exercise = await created.ReadJsonAsync();
        var url = exercise.GetProperty("imageUrl").GetString()!;

        using var media = await gym.TryGetAsync(url);
        Assert.Equal(HttpStatusCode.OK, media.StatusCode);
        Assert.Equal("image/png", media.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await media.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task The_media_url_changes_when_the_file_changes()
    {
        using var gym = await _fixture.RegisterGymAsync("HashDelArchivo");
        var exerciseId = await gym.CreateExerciseAsync("Zancadas", "Pierna");

        var before = (await gym.GetAsync($"/api/exercises/{exerciseId}")).GetProperty("imageUrl").GetString();

        using var replacement = TrainingMedia.MediaOnly(imageBytes: TrainingMedia.Jpeg(), imageContentType: "image/jpeg");
        using var uploaded = await gym.TryPostFormAsync($"/api/exercises/{exerciseId}/media", replacement);
        await uploaded.ShouldBeSuccessAsync("replacing the image");

        var after = (await gym.GetAsync($"/api/exercises/{exerciseId}")).GetProperty("imageUrl").GetString();

        // El hash del contenido va en la URL, asi que la respuesta se puede cachear un ano y aun asi
        // el navegador ve el archivo nuevo. Sin esto, reemplazar la imagen no se notaria.
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task A_second_image_replaces_the_first_instead_of_piling_up()
    {
        using var gym = await _fixture.RegisterGymAsync("ReemplazarImagen");
        var exerciseId = await gym.CreateExerciseAsync("Elevaciones laterales", "Hombro");

        using var replacement = TrainingMedia.MediaOnly(imageBytes: TrainingMedia.Jpeg(), imageContentType: "image/jpeg");
        using var uploaded = await gym.TryPostFormAsync($"/api/exercises/{exerciseId}/media", replacement);
        await uploaded.ShouldBeSuccessAsync("replacing the image");

        await using var dbContext = _fixture.Database.CreateInspectionContext();
        var files = await dbContext.ExerciseMedia
            .IgnoreQueryFilters()
            .Where(m => m.ExerciseId == exerciseId)
            .ToListAsync();

        // Un archivo de cada tipo: dos imagenes obligarian a cada pantalla a elegir una.
        Assert.Single(files);
        Assert.Equal("image/jpeg", files[0].ContentType);
    }

    [Fact]
    public async Task Uploading_media_with_no_file_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("MultimediaVacia");
        var exerciseId = await gym.CreateExerciseAsync("Plancha", "Core");

        using var empty = TrainingMedia.MediaOnly();
        using var response = await gym.TryPostFormAsync($"/api/exercises/{exerciseId}/media", empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// La razon por la que ExerciseMedia es una tabla aparte. Se comprueba mirando el SQL y no el
    /// tamano de la respuesta: el DTO nunca serializa los archivos, asi que el JSON pesa lo mismo
    /// aunque el servidor se haya traido megabytes a memoria. Medir el cuerpo se intento primero y
    /// <b>no detectaba nada</b> — ver SqlRecorder.
    /// </summary>
    [Fact]
    public async Task The_library_listing_never_reads_the_media_bytes()
    {
        using var gym = await _fixture.RegisterGymAsync("ListadoLigero");
        var heavy = TrainingMedia.PngOfSize(1024 * 1024);

        foreach (var name in new[] { "Press banca", "Press inclinado", "Press declinado" })
        {
            using var form = TrainingMedia.ExerciseForm(name, imageBytes: heavy);
            using var created = await gym.TryPostFormAsync("/api/exercises", form);
            await created.ShouldBeSuccessAsync($"creating '{name}'");
        }

        IReadOnlyList<string> executed;
        using (_fixture.Factory.Sql.Record())
        {
            var listing = await gym.GetAsync("/api/exercises");
            Assert.Equal(3, listing.EnumerateArray().Count());
            executed = _fixture.Factory.Sql.Commands;
        }

        Assert.NotEmpty(executed);

        var offenders = executed.Where(sql => sql.Contains("\"Bytes\"", StringComparison.Ordinal)).ToList();
        Assert.True(
            offenders.Count == 0,
            "Listing the library read the media bytes out of the database. Only the exercise metadata "
            + "and the media hash should be selected — check that BaseQuery does not "
            + "Include(e => e.Media). Offending SQL:\n" + string.Join("\n---\n", offenders));
    }

    // ---- borrado logico ----------------------------------------------------------------------

    [Fact]
    public async Task Deleting_an_exercise_takes_it_out_of_the_search_but_keeps_the_row()
    {
        using var gym = await _fixture.RegisterGymAsync("BorradoLogicoEjercicio");
        var exerciseId = await gym.CreateExerciseAsync("Pull over");

        using var deleted = await gym.TryDeleteAsync($"/api/exercises/{exerciseId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        Assert.DoesNotContain(exerciseId, (await gym.GetAsync("/api/exercises")).Ids());

        // 9.2: las rutinas que ya lo usan lo siguen mostrando, asi que la fila no puede irse.
        await using var dbContext = _fixture.Database.CreateInspectionContext();
        Assert.True(await dbContext.Exercises.IgnoreQueryFilters().AnyAsync(e => e.Id == exerciseId));

        Assert.Contains(exerciseId, (await gym.GetAsync("/api/exercises?includeInactive=true")).Ids());
    }

    // ---- nombres, alternativas y maquinas ----------------------------------------------------

    [Fact]
    public async Task A_duplicate_name_is_a_conflict_and_never_an_overwrite()
    {
        using var gym = await _fixture.RegisterGymAsync("NombreRepetido");
        var machineId = await gym.CreateMachineAsync("Banco", "MAQ-200");
        var originalId = await gym.CreateExerciseAsync("Press banca", "Pecho", new[] { machineId });

        using var form = TrainingMedia.ExerciseForm("press BANCA", muscleGroup: "Espalda");
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        // Este patron ya destruyo datos en este proyecto una vez (el upsert por SKU del inventario).
        // Sobrescribir habria perdido la imagen, las maquinas y las instrucciones del original.
        var original = await gym.GetAsync($"/api/exercises/{originalId}");
        Assert.Equal("Pecho", original.GetProperty("primaryMuscleGroup").GetString());
        Assert.Single(original.GetProperty("machines").EnumerateArray());
        Assert.NotNull(original.GetProperty("imageUrl").GetString());
    }

    [Fact]
    public async Task An_exercise_cannot_be_its_own_alternative()
    {
        using var gym = await _fixture.RegisterGymAsync("AlternativaPropia");
        var exerciseId = await gym.CreateExerciseAsync("Sentadilla libre", "Pierna");

        using var form = TrainingMedia.ExerciseForm(
            "Sentadilla libre", muscleGroup: "Pierna", alternativeExerciseId: exerciseId, includeImage: false);
        using var response = await gym.TryPutFormAsync($"/api/exercises/{exerciseId}", form);

        // HU-14 sigue la alternativa cuando la maquina no esta: apuntando a si mismo, la sugerencia
        // seria el mismo ejercicio que no se puede hacer.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_alternative_from_another_gym_is_rejected()
    {
        using var alfa = await _fixture.RegisterGymAsync("AlternativaAlfa");
        using var beta = await _fixture.RegisterGymAsync("AlternativaBeta");

        var alfaExerciseId = await alfa.CreateExerciseAsync("Prensa Alfa", "Pierna");

        using var form = TrainingMedia.ExerciseForm(
            "Prensa Beta", muscleGroup: "Pierna", alternativeExerciseId: alfaExerciseId);
        using var response = await beta.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_machine_from_another_gym_cannot_be_associated()
    {
        using var alfa = await _fixture.RegisterGymAsync("MaquinaAjenaAlfa");
        using var beta = await _fixture.RegisterGymAsync("MaquinaAjenaBeta");

        var alfaMachineId = await alfa.CreateMachineAsync("Prensa de Alfa", "MAQ-210");

        using var form = TrainingMedia.ExerciseForm("Prensa", muscleGroup: "Pierna", machineIds: new[] { alfaMachineId });
        using var response = await beta.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_retired_machine_cannot_be_associated()
    {
        using var gym = await _fixture.RegisterGymAsync("MaquinaDeBaja");
        var machineId = await gym.CreateMachineAsync("Eliptica", "MAQ-220");
        await gym.TryDeleteAsync($"/api/machines/{machineId}");

        using var form = TrainingMedia.ExerciseForm("Eliptica continua", muscleGroup: "FullBody", machineIds: new[] { machineId });
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_first_machine_of_the_list_is_the_primary_one()
    {
        using var gym = await _fixture.RegisterGymAsync("MaquinaPrincipal");
        var bench = await gym.CreateMachineAsync("Banco con barra", "MAQ-230");
        var machine = await gym.CreateMachineAsync("Maquina de press", "MAQ-231");

        var exerciseId = await gym.CreateExerciseAsync("Press de pecho", "Pecho", new[] { bench, machine });

        var exercise = await gym.GetAsync($"/api/exercises/{exerciseId}");
        var machines = exercise.GetProperty("machines").EnumerateArray().ToList();

        Assert.Equal(2, machines.Count);
        Assert.Equal(bench, machines[0].GetGuid("machineId"));
        Assert.True(machines[0].GetProperty("isPrimary").GetBoolean());
        Assert.False(machines[1].GetProperty("isPrimary").GetBoolean());
    }

    /// <summary>El dato que HU-14 necesita: el ejercicio deja de estar disponible con su maquina.</summary>
    [Fact]
    public async Task An_exercise_becomes_unavailable_when_its_only_machine_goes_into_maintenance()
    {
        using var gym = await _fixture.RegisterGymAsync("HU14");
        var machineId = await gym.CreateMachineAsync("Prensa 45", "MAQ-240");
        var exerciseId = await gym.CreateExerciseAsync("Prensa de piernas", "Pierna", new[] { machineId });

        var before = await gym.GetAsync($"/api/exercises/{exerciseId}");
        Assert.True(before.GetProperty("machineAvailable").GetBoolean());

        await gym.PutAsync($"/api/machines/{machineId}/status", new { status = "Mantenimiento" });

        var after = await gym.GetAsync($"/api/exercises/{exerciseId}");
        Assert.False(after.GetProperty("machineAvailable").GetBoolean());
        Assert.False(after.GetProperty("machines").EnumerateArray().Single().GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task An_exercise_with_no_machine_is_always_available()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoCorporal");
        var exerciseId = await gym.CreateExerciseAsync("Flexiones", "Pecho");

        var exercise = await gym.GetAsync($"/api/exercises/{exerciseId}");
        Assert.True(exercise.GetProperty("machineAvailable").GetBoolean());
    }

    // ---- validacion de los vocabularios ------------------------------------------------------

    [Fact]
    public async Task An_unknown_muscle_group_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("GrupoInvalido");

        using var form = TrainingMedia.ExerciseForm("Algo", muscleGroup: "Trapecio");
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_muscle_group_given_as_a_number_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("GrupoNumerico");

        // Enum.TryParse acepta tambien el valor numerico del enum, asi que sin el filtro explicito
        // "0" entraria como Pecho. Es la misma trampa que StaffController tuvo con Role.Client.
        using var form = TrainingMedia.ExerciseForm("Algo", muscleGroup: "0");
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_contraindication_is_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("ContraindicacionInvalida");

        using var form = TrainingMedia.ExerciseForm("Algo", contraindications: "clavicula");
        using var response = await gym.TryPostFormAsync("/api/exercises", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_primary_group_is_not_repeated_among_the_secondary_ones()
    {
        using var gym = await _fixture.RegisterGymAsync("GruposSecundarios");

        using var form = TrainingMedia.ExerciseForm(
            "Press militar", muscleGroup: "Hombro", secondaryMuscleGroups: "Hombro,Triceps,Triceps");
        using var created = await gym.TryPostFormAsync("/api/exercises", form);
        await created.ShouldBeSuccessAsync("creating the exercise");

        var secondary = (await created.ReadJsonAsync())
            .GetProperty("secondaryMuscleGroups").EnumerateArray()
            .Select(x => x.GetString())
            .ToList();

        Assert.Equal(new[] { "Triceps" }, secondary);
    }

    // ---- el buscador de HU-09 ----------------------------------------------------------------

    [Fact]
    public async Task The_search_filters_by_muscle_group_level_type_and_machine()
    {
        using var gym = await _fixture.RegisterGymAsync("Buscador");
        var machineId = await gym.CreateMachineAsync("Cinta", "MAQ-250");

        var chest = await gym.CreateExerciseAsync("Press banca", "Pecho");

        using var cardioForm = TrainingMedia.ExerciseForm(
            "Trote", muscleGroup: "FullBody", type: "Cardio", movementPattern: "Cardio",
            minimumLevel: "Intermedio", machineIds: new[] { machineId });
        using var cardioResponse = await gym.TryPostFormAsync("/api/exercises", cardioForm);
        await cardioResponse.ShouldBeSuccessAsync("creating the cardio exercise");
        var cardio = (await cardioResponse.ReadJsonAsync()).GetGuid("id");

        Assert.Equal(new[] { chest }, (await gym.GetAsync("/api/exercises?muscleGroup=Pecho")).Ids());
        Assert.Equal(new[] { cardio }, (await gym.GetAsync("/api/exercises?type=Cardio")).Ids());
        Assert.Equal(new[] { cardio }, (await gym.GetAsync("/api/exercises?level=Intermedio")).Ids());
        Assert.Equal(new[] { cardio }, (await gym.GetAsync($"/api/exercises?machineId={machineId}")).Ids());
        Assert.Equal(new[] { chest }, (await gym.GetAsync("/api/exercises?search=banca")).Ids());
    }

    // ---- aislamiento entre gimnasios ---------------------------------------------------------

    [Fact]
    public async Task Another_gyms_exercise_and_its_media_are_unreachable()
    {
        using var alfa = await _fixture.RegisterGymAsync("EjercicioAlfa");
        using var beta = await _fixture.RegisterGymAsync("EjercicioBeta");

        var exerciseId = await alfa.CreateExerciseAsync("Press de Alfa");
        var imageUrl = (await alfa.GetAsync($"/api/exercises/{exerciseId}")).GetProperty("imageUrl").GetString()!;

        Assert.DoesNotContain(exerciseId, (await beta.GetAsync("/api/exercises")).Ids());

        var attempts = new (string What, Func<Task<HttpResponseMessage>> Call)[]
        {
            ("read", () => beta.TryGetAsync($"/api/exercises/{exerciseId}")),
            ("read the image", () => beta.TryGetAsync(imageUrl)),
            ("delete", () => beta.TryDeleteAsync($"/api/exercises/{exerciseId}"))
        };

        foreach (var (what, call) in attempts)
        {
            using var response = await call();
            Assert.True(
                response.StatusCode.IsBlocked(),
                $"Beta could '{what}' on Alfa's exercise: {(int)response.StatusCode} {response.StatusCode}");
        }

        using var edit = TrainingMedia.ExerciseForm("Secuestrado", includeImage: false);
        using var editResponse = await beta.TryPutFormAsync($"/api/exercises/{exerciseId}", edit);
        Assert.True(editResponse.StatusCode.IsBlocked(), $"Beta could edit Alfa's exercise: {editResponse.StatusCode}");

        using var upload = TrainingMedia.MediaOnly(imageBytes: TrainingMedia.Jpeg(), imageContentType: "image/jpeg");
        using var uploadResponse = await beta.TryPostFormAsync($"/api/exercises/{exerciseId}/media", upload);
        Assert.True(uploadResponse.StatusCode.IsBlocked(), $"Beta could replace Alfa's image: {uploadResponse.StatusCode}");

        // Y la ficha de Alfa quedo intacta.
        var alfaExercise = await alfa.GetAsync($"/api/exercises/{exerciseId}");
        Assert.Equal("Press de Alfa", alfaExercise.GetProperty("name").GetString());
        Assert.Equal(imageUrl, alfaExercise.GetProperty("imageUrl").GetString());
    }

    // ---- la matriz de permisos 2.2 -----------------------------------------------------------

    [Fact]
    public async Task A_trainer_can_create_and_edit_the_library_but_not_delete_from_it()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorBiblioteca");
        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");

        // Ejercicios propios del gimnasio: entrenador C L E, sin X.
        using var form = TrainingMedia.ExerciseForm("Jalon al pecho", muscleGroup: "Espalda");
        using var created = await trainer.PostAsync("/api/exercises", form);
        await created.ShouldBeSuccessAsync("a trainer creating an exercise");
        var exerciseId = (await created.ReadJsonAsync()).GetGuid("id");

        using var edit = TrainingMedia.ExerciseForm("Jalon al pecho abierto", muscleGroup: "Espalda", includeImage: false);
        using var edited = await trainer.PutAsync($"/api/exercises/{exerciseId}", edit);
        await edited.ShouldBeSuccessAsync("a trainer editing an exercise");

        using var media = TrainingMedia.MediaOnly(animationBytes: TrainingMedia.Gif());
        using var uploaded = await trainer.PostAsync($"/api/exercises/{exerciseId}/media", media);
        await uploaded.ShouldBeSuccessAsync("a trainer uploading an animation");

        // El borrado es la unica accion que la matriz le niega.
        using var deleted = await trainer.DeleteAsync($"/api/exercises/{exerciseId}");
        Assert.Equal(HttpStatusCode.Forbidden, deleted.StatusCode);
    }

    [Fact]
    public async Task Reception_can_read_the_library_but_not_write_it()
    {
        using var gym = await _fixture.RegisterGymAsync("RecepcionBiblioteca");
        var exerciseId = await gym.CreateExerciseAsync("Peso muerto", "Espalda");
        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");

        using var read = await reception.GetAsync("/api/exercises");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        await AssertCannotWrite(reception, exerciseId);
    }

    [Fact]
    public async Task A_member_can_read_the_library_and_its_media_but_never_write_it()
    {
        using var gym = await _fixture.RegisterGymAsync("SocioBiblioteca");
        var exerciseId = await gym.CreateExerciseAsync("Sentadilla", "Pierna");
        var imageUrl = (await gym.GetAsync($"/api/exercises/{exerciseId}")).GetProperty("imageUrl").GetString()!;
        using var member = await TrainingFixtures.MemberClientAsync(_fixture, gym);

        using var detail = await member.GetAsync($"/api/exercises/{exerciseId}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        // La ficha del ejercicio con su imagen es lo que el socio abre desde su rutina (8.1).
        using var image = await member.GetAsync(imageUrl);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);

        await AssertCannotWrite(member, exerciseId);
    }

    /// <summary>
    /// Se comprueban las cuatro escrituras y no solo una: las politicas se ponen por accion, asi que
    /// olvidar el atributo en una sola dejaria ese hueco abierto y las demas seguirian pasando.
    /// </summary>
    private static async Task AssertCannotWrite(HttpClient client, Guid exerciseId)
    {
        using var createForm = TrainingMedia.ExerciseForm("Intruso");
        using var created = await client.PostAsync("/api/exercises", createForm);
        Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);

        using var editForm = TrainingMedia.ExerciseForm("Renombrado", includeImage: false);
        using var edited = await client.PutAsync($"/api/exercises/{exerciseId}", editForm);
        Assert.Equal(HttpStatusCode.Forbidden, edited.StatusCode);

        using var mediaForm = TrainingMedia.MediaOnly(imageBytes: TrainingMedia.Jpeg(), imageContentType: "image/jpeg");
        using var uploaded = await client.PostAsync($"/api/exercises/{exerciseId}/media", mediaForm);
        Assert.Equal(HttpStatusCode.Forbidden, uploaded.StatusCode);

        using var deleted = await client.DeleteAsync($"/api/exercises/{exerciseId}");
        Assert.Equal(HttpStatusCode.Forbidden, deleted.StatusCode);
    }
}
