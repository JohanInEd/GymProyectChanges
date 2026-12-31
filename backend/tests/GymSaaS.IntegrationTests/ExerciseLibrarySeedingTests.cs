using System.Text.Json;
using GymSaaS.Application.Abstractions;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// La biblioteca inicial: al registrarse, un gimnasio recibe el catalogo estandar de ejercicios para
/// que el entrenador tenga que <b>asignar</b> desde el primer dia y rara vez tenga que <b>crear</b>.
/// <para>
/// El disparo automatico (registro y arranque) esta apagado en las pruebas — <c>Seed:ExerciseLibrary
/// = false</c> en <see cref="GymApiFactory"/> — para que el resto de la suite siga asumiendo un
/// gimnasio vacio. Aqui se ejercita el sembrador directamente; que el registro real lo llame se
/// verifica en el navegador.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ExerciseLibrarySeedingTests
{
    private readonly ApiFixture _fixture;

    public ExerciseLibrarySeedingTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Seeding_fills_an_empty_gym_with_the_whole_catalogue_without_images()
    {
        using var gym = await _fixture.RegisterGymAsync("Sembrado");

        // Con el disparo automatico apagado en pruebas, el gimnasio nace con la biblioteca vacia.
        Assert.Empty((await gym.GetAsync("/api/exercises")).EnumerateArray());

        var created = await SeedAsync(gym.TenantId);
        Assert.Equal(ExercisePresets.All.Count, created);

        var library = (await gym.GetAsync("/api/exercises")).EnumerateArray().ToList();
        Assert.Equal(ExercisePresets.All.Count, library.Count);

        // Entran sin foto, igual que el catalogo: ya se pueden asignar en una rutina y la imagen se
        // sube despues. Es la misma marca "Sin foto" que ve el entrenador.
        Assert.All(library, exercise =>
            Assert.Equal(JsonValueKind.Null, exercise.GetProperty("imageUrl").ValueKind));
    }

    [Fact]
    public async Task Seeding_an_already_stocked_gym_does_nothing()
    {
        using var gym = await _fixture.RegisterGymAsync("YaSembrado");

        Assert.Equal(ExercisePresets.All.Count, await SeedAsync(gym.TenantId));

        // Segunda vez: no duplica ni sobrescribe. Es la misma decision que el 409 del ejercicio
        // repetido; sembrar dos veces por un reinicio no rompe nada.
        Assert.Equal(0, await SeedAsync(gym.TenantId));

        var library = (await gym.GetAsync("/api/exercises")).EnumerateArray().ToList();
        Assert.Equal(ExercisePresets.All.Count, library.Count);
    }

    [Fact]
    public async Task Seeding_adds_the_missing_catalogue_without_touching_the_gyms_own_exercises()
    {
        using var gym = await _fixture.RegisterGymAsync("ConUnoPropio");

        // Un gimnasio que ya tiene un ejercicio propio (no del catalogo). Es el caso real que fallaba:
        // con "solo los gimnasios vacios" este se saltaba y el entrenador seguia sin nada que asignar.
        await gym.CreateExerciseAsync("Mi ejercicio propio");

        var created = await SeedAsync(gym.TenantId);
        Assert.Equal(ExercisePresets.All.Count, created);

        var library = (await gym.GetAsync("/api/exercises")).EnumerateArray().ToList();
        // El catalogo entero mas el ejercicio propio, que no se toca.
        Assert.Equal(ExercisePresets.All.Count + 1, library.Count);
        Assert.Contains(library, exercise => exercise.GetProperty("name").GetString() == "Mi ejercicio propio");
    }

    // ---- el catalogo sigue creciendo: fichas corregidas y renombradas ---------------------------
    // La copia queda ligada a su ficha por la clave. Lo que se prueba es la promesa al gimnasio: lo que
    // no toco recibe las mejoras del catalogo; lo que edito, renombro o borro es suyo y no vuelve.

    private const string RevisedInstructions = "Version corregida de la ficha: escapulas juntas, pies firmes y bajada en tres segundos.";

    [Fact]
    public async Task An_improved_catalogue_entry_reaches_a_copy_the_gym_never_edited()
    {
        using var gym = await _fixture.RegisterGymAsync("FichaMejorada");
        await SeedAsync(gym.TenantId);

        var result = await SyncAsync(gym.TenantId, ReviseFirst(p => p with { Instructions = RevisedInstructions }));

        // Antes, copiar era para siempre: la correccion solo la veian los gimnasios nuevos.
        Assert.Equal(1, result.Updated);
        Assert.Equal(0, result.Created);
        var copy = await ExerciseNamedAsync(gym, First.Name);
        Assert.Equal(RevisedInstructions, copy.GetProperty("instructions").GetString());
    }

    [Fact]
    public async Task A_copy_the_gym_edited_keeps_its_own_version()
    {
        using var gym = await _fixture.RegisterGymAsync("FichaEditada");
        await SeedAsync(gym.TenantId);
        var copyId = (await ExerciseNamedAsync(gym, First.Name)).GetGuid("id");
        await SaveAsync(gym, copyId, First with { Instructions = "Como lo explica nuestro entrenador." });

        var result = await SyncAsync(gym.TenantId, ReviseFirst(p => p with { Instructions = RevisedInstructions }));

        // Sobrescribir lo que el gimnasio escribio seria el mismo error que el 409 evita al crear.
        Assert.Equal(0, result.Updated);
        var copy = await ExerciseNamedAsync(gym, First.Name);
        Assert.Equal("Como lo explica nuestro entrenador.", copy.GetProperty("instructions").GetString());
    }

    [Fact]
    public async Task Saving_a_copy_without_changes_still_lets_the_catalogue_update_it()
    {
        using var gym = await _fixture.RegisterGymAsync("FichaGuardada");
        await SeedAsync(gym.TenantId);
        var copyId = (await ExerciseNamedAsync(gym, First.Name)).GetGuid("id");

        // Abrir la ficha y guardarla tal cual es lo que hace el entrenador para subirle la foto. El
        // formulario reenvia las listas en su orden y el texto recortado; nada de eso es una edicion.
        await SaveAsync(gym, copyId, First);

        var result = await SyncAsync(gym.TenantId, ReviseFirst(p => p with { Instructions = RevisedInstructions }));

        Assert.Equal(1, result.Updated);
    }

    [Fact]
    public async Task Renaming_an_entry_in_the_catalogue_renames_the_copy_instead_of_duplicating_it()
    {
        using var gym = await _fixture.RegisterGymAsync("FichaRenombrada");
        await SeedAsync(gym.TenantId);

        var result = await SyncAsync(gym.TenantId, ReviseFirst(p => p with { Name = "Press de banca plano con barra" }));

        // Con el nombre como identidad, corregir un nombre en el codigo dejaba a cada gimnasio con dos.
        Assert.Equal(0, result.Created);
        Assert.Equal(1, result.Updated);
        var names = (await gym.GetAsync("/api/exercises")).EnumerateArray()
            .Select(e => e.GetProperty("name").GetString())
            .ToList();
        Assert.Equal(ExercisePresets.All.Count, names.Count);
        Assert.Contains("Press de banca plano con barra", names);
        Assert.DoesNotContain(First.Name, names);
    }

    [Fact]
    public async Task A_copy_the_gym_renamed_does_not_bring_the_original_back()
    {
        using var gym = await _fixture.RegisterGymAsync("RenombradaPorElGym");
        await SeedAsync(gym.TenantId);
        var copyId = (await ExerciseNamedAsync(gym, First.Name)).GetGuid("id");
        await SaveAsync(gym, copyId, First with { Name = "Press plano del gimnasio" });

        // El nombre quedo libre, y comparando por nombre el siguiente arranque volvia a sembrarlo.
        Assert.Equal(0, await SeedAsync(gym.TenantId));
        Assert.Equal(ExercisePresets.All.Count, (await gym.GetAsync("/api/exercises")).GetArrayLength());
    }

    [Fact]
    public async Task A_deleted_copy_stays_deleted_when_the_catalogue_improves_it()
    {
        using var gym = await _fixture.RegisterGymAsync("FichaBorrada");
        await SeedAsync(gym.TenantId);
        var copyId = (await ExerciseNamedAsync(gym, First.Name)).GetGuid("id");
        using var deleted = await gym.TryDeleteAsync($"/api/exercises/{copyId}");
        await deleted.ShouldBeSuccessAsync("deleting a catalogue copy");

        var result = await SyncAsync(gym.TenantId, ReviseFirst(p => p with { Name = "Press de banca plano con barra" }));

        Assert.Equal(0, result.Created);
        var names = (await gym.GetAsync("/api/exercises")).EnumerateArray()
            .Select(e => e.GetProperty("name").GetString())
            .ToList();
        Assert.DoesNotContain(First.Name, names);
        Assert.DoesNotContain("Press de banca plano con barra", names);
    }

    [Fact]
    public async Task Copies_from_before_the_catalogue_key_are_linked_by_name_and_then_kept_up_to_date()
    {
        using var gym = await _fixture.RegisterGymAsync("CopiasViejas");
        await SeedAsync(gym.TenantId);

        // Lo que hay en produccion hoy: copias sembradas por nombre, sin clave ni huella.
        await using (var db = _fixture.Database.CreateInspectionContext())
        {
            await db.Exercises
                .IgnoreQueryFilters()
                .Where(e => e.TenantId == gym.TenantId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(e => e.CatalogKey, (string?)null)
                    .SetProperty(e => e.CatalogHash, (string?)null));
        }

        var linking = await SyncAsync(gym.TenantId, ExercisePresets.All);
        Assert.Equal(ExercisePresets.All.Count, linking.Linked);
        Assert.Equal(0, linking.Created);

        var result = await SyncAsync(gym.TenantId, ReviseFirst(p => p with { Instructions = RevisedInstructions }));
        Assert.Equal(1, result.Updated);
    }

    [Fact]
    public async Task Importing_a_catalogue_entry_the_gym_renamed_is_skipped()
    {
        using var gym = await _fixture.RegisterGymAsync("ImportarRenombrada");
        await SeedAsync(gym.TenantId);
        var copyId = (await ExerciseNamedAsync(gym, First.Name)).GetGuid("id");
        await SaveAsync(gym, copyId, First with { Name = "Press plano del gimnasio" });

        var presets = await gym.GetAsync("/api/exercises/presets");
        var listed = presets.EnumerateArray().Single(p => p.GetProperty("key").GetString() == First.Key);
        Assert.True(listed.GetProperty("alreadyInLibrary").GetBoolean());

        var imported = await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { First.Key } });
        Assert.Equal(0, imported.GetProperty("imported").GetInt32());
    }

    // ---- fichas completadas: material, musculos, patron corregido y alternativo ------------------

    [Fact]
    public async Task A_copy_seeded_before_the_richer_entries_is_brought_up_to_date_even_with_a_photo()
    {
        using var gym = await _fixture.RegisterGymAsync("CopiaVieja");
        await SeedAsync(gym.TenantId);
        await SimulatePreviousCatalogueAsync(gym.TenantId);

        var result = await SyncAsync(gym.TenantId, ExercisePresets.All);

        // Comparadas con la ficha de hoy, todas habrian quedado como "personalizadas" para siempre. Y
        // con "nunca tocada" como criterio, tambien: subir la foto mueve UpdatedAt.
        Assert.Equal(ExercisePresets.All.Count, result.Linked);
        Assert.Equal(ExercisePresets.All.Count, result.Updated);
        var curl = await ExerciseNamedAsync(gym, "Curl de biceps con barra");
        Assert.Equal("Aislamiento", curl.GetProperty("movementPattern").GetString());
        Assert.Equal("Barra", curl.GetProperty("equipmentCategory").GetString());
        Assert.Contains("Antebrazo", curl.GetProperty("secondaryMuscles").EnumerateArray().Select(m => m.GetString()));
    }

    [Fact]
    public async Task A_copy_seeded_before_the_richer_entries_that_the_gym_rewrote_is_left_alone()
    {
        using var gym = await _fixture.RegisterGymAsync("CopiaViejaEditada");
        await SeedAsync(gym.TenantId);
        await SimulatePreviousCatalogueAsync(gym.TenantId);
        await using (var db = _fixture.Database.CreateInspectionContext())
        {
            await db.Exercises
                .IgnoreQueryFilters()
                .Where(e => e.TenantId == gym.TenantId && e.Name == "Curl de biceps con barra")
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.Instructions, "Como lo ensena nuestro entrenador."));
        }

        var result = await SyncAsync(gym.TenantId, ExercisePresets.All);

        Assert.Equal(ExercisePresets.All.Count - 1, result.Updated);
        var curl = await ExerciseNamedAsync(gym, "Curl de biceps con barra");
        Assert.Equal("TraccionVertical", curl.GetProperty("movementPattern").GetString());
        Assert.Equal("Como lo ensena nuestro entrenador.", curl.GetProperty("instructions").GetString());
    }

    /// <summary>
    /// Deja la biblioteca como la sembraba la version anterior: sin clave, sin material ni musculos, el
    /// curl todavia como traccion vertical, y todas con la foto ya subida (UpdatedAt movido).
    /// </summary>
    private async Task SimulatePreviousCatalogueAsync(Guid tenantId)
    {
        await using var db = _fixture.Database.CreateInspectionContext();
        await db.Exercises
            .IgnoreQueryFilters()
            .Where(e => e.TenantId == tenantId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(e => e.CatalogKey, (string?)null)
                .SetProperty(e => e.CatalogHash, (string?)null)
                .SetProperty(e => e.EquipmentCategory, EquipmentCategory.Otro)
                .SetProperty(e => e.PrimaryMuscles, new List<string>())
                .SetProperty(e => e.SecondaryMuscles, new List<string>())
                .SetProperty(e => e.UpdatedAt, e => e.CreatedAt.AddDays(3)));
        await db.Exercises
            .IgnoreQueryFilters()
            .Where(e => e.TenantId == tenantId && e.Name == "Curl de biceps con barra")
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.MovementPattern, MovementPattern.TraccionVertical));
    }

    [Fact]
    public async Task A_hand_made_exercise_with_a_catalogue_name_is_linked_but_never_overwritten()
    {
        using var gym = await _fixture.RegisterGymAsync("PropioConNombre");

        // Creado a mano antes del sembrado y nunca editado, igual que una copia intacta. Lo que lo
        // distingue es que no trae el texto de la ficha.
        var ownId = await gym.CreateExerciseAsync("Dominadas", muscleGroup: "Espalda");

        var result = await SyncAsync(gym.TenantId, ExercisePresets.All);

        Assert.Equal(1, result.Linked);
        var own = await gym.GetAsync($"/api/exercises/{ownId}");
        Assert.NotEqual(
            ExercisePresets.All.Single(p => p.Key == "dominadas").Instructions,
            own.GetProperty("instructions").GetString());
        Assert.Equal("Otro", own.GetProperty("equipmentCategory").GetString());
    }

    [Fact]
    public async Task Seeding_links_each_machine_exercise_to_its_alternative()
    {
        using var gym = await _fixture.RegisterGymAsync("Alternativos");
        await SeedAsync(gym.TenantId);

        // HU-14: si la prensa esta en mantenimiento, la rutina del socio muestra la sentadilla goblet
        // en lugar de "consulta con tu entrenador".
        var press = await ExerciseNamedAsync(gym, "Prensa de piernas");
        var goblet = await ExerciseNamedAsync(gym, "Sentadilla goblet");
        Assert.Equal(goblet.GetGuid("id"), press.GetProperty("alternativeExerciseId").GetGuid());
    }

    [Fact]
    public async Task Importing_an_entry_also_links_its_alternative_when_the_gym_has_it()
    {
        using var gym = await _fixture.RegisterGymAsync("ImportarAlternativo");

        var imported = await gym.PostAsync("/api/exercises/presets/import", new { keys = new[] { "prensa-piernas", "sentadilla-goblet" } });
        Assert.Equal(2, imported.GetProperty("imported").GetInt32());

        var press = await ExerciseNamedAsync(gym, "Prensa de piernas");
        var goblet = await ExerciseNamedAsync(gym, "Sentadilla goblet");
        Assert.Equal(goblet.GetGuid("id"), press.GetProperty("alternativeExerciseId").GetGuid());
    }

    private static ExercisePreset First => ExercisePresets.All[0];

    private static IReadOnlyList<ExercisePreset> ReviseFirst(Func<ExercisePreset, ExercisePreset> revise) =>
        ExercisePresets.All.Select((preset, index) => index == 0 ? revise(preset) : preset).ToList();

    private static async Task<JsonElement> ExerciseNamedAsync(GymSession gym, string name) =>
        (await gym.GetAsync("/api/exercises")).EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == name);

    /// <summary>Guarda la ficha desde el formulario de edicion, con el contenido de la ficha dada.</summary>
    private static async Task SaveAsync(GymSession gym, Guid exerciseId, ExercisePreset content)
    {
        // Las listas al reves y el texto con espacios: como podria reenviarlas una pantalla, y no
        // deben contar como una edicion.
        using var form = new MultipartFormDataContent
        {
            { new StringContent(content.Name), "Name" },
            { new StringContent(content.PrimaryMuscleGroup.ToString()), "PrimaryMuscleGroup" },
            { new StringContent(string.Join(',', content.SecondaryMuscleGroups.Reverse())), "SecondaryMuscleGroups" },
            { new StringContent(content.Type.ToString()), "Type" },
            { new StringContent(content.MovementPattern.ToString()), "MovementPattern" },
            { new StringContent(content.MinimumLevel.ToString()), "MinimumLevel" },
            { new StringContent(content.IsCompound ? "true" : "false"), "IsCompound" },
            { new StringContent($"  {content.Instructions}  "), "Instructions" },
            { new StringContent(content.CommonMistakes), "CommonMistakes" },
            { new StringContent(string.Join(',', content.Contraindications.Reverse())), "Contraindications" }
        };

        using var response = await gym.TryPutFormAsync($"/api/exercises/{exerciseId}", form);
        await response.ShouldBeSuccessAsync($"saving exercise '{content.Name}'");
    }

    private async Task<int> SeedAsync(Guid tenantId)
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<IExerciseLibrarySeeder>();
        return await seeder.SeedAsync(tenantId, CancellationToken.None);
    }

    private async Task<ExerciseLibrarySyncResult> SyncAsync(Guid tenantId, IReadOnlyList<ExercisePreset> catalogue)
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<IExerciseLibrarySeeder>();
        return await seeder.SyncAsync(tenantId, catalogue, CancellationToken.None);
    }
}
