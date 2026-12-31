using System.Net;
using System.Net.Http.Json;
using GymSaaS.Domain.Common;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Proteccion de lesiones del socio y ejercicios modificables: las nueve zonas corporales, su
/// registro estructurado en la evaluacion y la regla que bloquea prescribir un ejercicio estricto
/// sobre una zona lesionada mientras permite los ejercicios marcados como modificables.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class InjuryProtectionTests
{
    private readonly ApiFixture _fixture;

    public InjuryProtectionTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Exercises_can_be_created_and_updated_with_new_zones_and_modifiable_flag()
    {
        using var gym = await _fixture.RegisterGymAsync("ZonasYModificables");

        var options = await gym.GetAsync("/api/exercises/options");
        var exposedZones = options.GetProperty("contraindications")
            .EnumerateArray()
            .Select(z => z.GetString()!)
            .ToArray();
        Assert.Equal(ContraindicationRules.Zones, exposedZones);

        using var createForm = TrainingMedia.ExerciseForm(
            "Movilidad articular guiada",
            muscleGroup: "FullBody",
            contraindications: "tobillo, pie, cuello, codo",
            isModifiable: true);
        using var createRes = await gym.TryPostFormAsync("/api/exercises", createForm);
        await createRes.ShouldBeSuccessAsync("creating modifiable exercise with new zones");

        var created = await createRes.ReadJsonAsync();
        var exerciseId = created.GetGuid("id");
        Assert.True(created.GetProperty("isModifiable").GetBoolean());
        Assert.Equal(
            new[] { "tobillo", "pie", "cuello", "codo" },
            created.GetProperty("contraindications").EnumerateArray().Select(x => x.GetString()));

        // Actualizar a estricto (isModifiable = false) conserva las zonas y apaga el flag.
        using var strictForm = TrainingMedia.ExerciseForm(
            "Movilidad articular guiada",
            muscleGroup: "FullBody",
            contraindications: "tobillo, codo",
            includeImage: false,
            isModifiable: false);
        using var strictRes = await gym.TryPutFormAsync($"/api/exercises/{exerciseId}", strictForm);
        await strictRes.ShouldBeSuccessAsync("updating exercise to non-modifiable");

        var updated = await strictRes.ReadJsonAsync();
        Assert.False(updated.GetProperty("isModifiable").GetBoolean());
        Assert.Equal(
            new[] { "tobillo", "codo" },
            updated.GetProperty("contraindications").EnumerateArray().Select(x => x.GetString()));

        // Sin contraindicaciones, IsModifiable nunca queda en true.
        using var noZonesForm = TrainingMedia.ExerciseForm(
            "Puente libre sin riesgo",
            muscleGroup: "Gluteo",
            isModifiable: true);
        using var noZonesRes = await gym.TryPostFormAsync("/api/exercises", noZonesForm);
        await noZonesRes.ShouldBeSuccessAsync("creating exercise without contraindications");

        var noZones = await noZonesRes.ReadJsonAsync();
        Assert.Empty(noZones.GetProperty("contraindications").EnumerateArray());
        Assert.False(noZones.GetProperty("isModifiable").GetBoolean());
    }

    [Fact]
    public async Task Assessments_save_and_return_injured_zones_and_reject_invalid_zone_names()
    {
        using var gym = await _fixture.RegisterGymAsync("EvaluacionZonas");
        using var memberClient = await TrainingFixtures.MemberClientAsync(_fixture, gym);
        var memberId = (await (await memberClient.GetAsync("/api/me/summary")).ReadJsonAsync()).GetGuid("memberId");

        using (var consent = await memberClient.PutAsync("/api/me/consent", null))
        {
            await consent.ShouldBeSuccessAsync("giving health consent");
        }

        // Zona invalida -> 400 BadRequest
        using (var invalidRes = await memberClient.PostAsJsonAsync(
                   "/api/me/assessment",
                   new { injuries = "Dolor raro", injuredZones = new[] { "tobillo", "clavicula" } },
                   Json.Options))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalidRes.StatusCode);
        }

        // Zonas validas (con espacios, mayusculas y duplicados) se normalizan conservando el orden.
        using (var saveRes = await memberClient.PostAsJsonAsync(
                   "/api/me/assessment",
                   new
                   {
                       injuries = "Esguince antiguo y epicondilitis leve",
                       injuredZones = new[] { "  Tobillo ", "CODO", "tobillo" }
                   },
                   Json.Options))
        {
            await saveRes.ShouldBeSuccessAsync("saving assessment with injured zones");
            var savedBody = await saveRes.ReadJsonAsync();
            var savedZones = savedBody
                .GetProperty("latest")
                .GetProperty("injuredZones")
                .EnumerateArray()
                .Select(z => z.GetString())
                .ToArray();
            Assert.Equal(new[] { "tobillo", "codo" }, savedZones);
        }

        // Lectura del socio en /api/me/assessment
        using (var meRes = await memberClient.GetAsync("/api/me/assessment"))
        {
            await meRes.ShouldBeSuccessAsync("reading own assessment");
            var meJson = await meRes.ReadJsonAsync();
            var meZones = meJson
                .GetProperty("latest")
                .GetProperty("injuredZones")
                .EnumerateArray()
                .Select(z => z.GetString())
                .ToArray();
            Assert.Equal(new[] { "tobillo", "codo" }, meZones);
        }

        // Lectura del personal en /api/members/{id}/assessments
        var staffView = await gym.GetAsync($"/api/members/{memberId}/assessments");
        var latestStaff = Assert.Single(staffView.GetProperty("assessments").EnumerateArray());
        var staffZones = latestStaff
            .GetProperty("injuredZones")
            .EnumerateArray()
            .Select(z => z.GetString())
            .ToArray();
        Assert.Equal(new[] { "tobillo", "codo" }, staffZones);
    }

    [Fact]
    public async Task Routine_creation_blocks_non_modifiable_injured_zones_and_allows_modifiable_without_notes_and_safe_exercises()
    {
        using var gym = await _fixture.RegisterGymAsync("ProteccionRutinas");
        using var memberClient = await TrainingFixtures.MemberClientAsync(_fixture, gym);
        var memberId = (await (await memberClient.GetAsync("/api/me/summary")).ReadJsonAsync()).GetGuid("memberId");

        using (var consent = await memberClient.PutAsync("/api/me/consent", null))
        {
            await consent.ShouldBeSuccessAsync("giving health consent");
        }

        using (var assessment = await memberClient.PostAsJsonAsync(
                   "/api/me/assessment",
                   new
                   {
                       injuries = "Esguince de tobillo y molestia en codo",
                       injuredZones = new[] { "tobillo", "codo" }
                   },
                   Json.Options))
        {
            await assessment.ShouldBeSuccessAsync("saving injured zones");
        }

        // 1. Ejercicio estricto sobre zona lesionada ("tobillo", isModifiable: false)
        Guid strictAnkleExerciseId;
        using (var form = TrainingMedia.ExerciseForm(
                   "Saltos pliometricos estrictos",
                   muscleGroup: "Pierna",
                   contraindications: "tobillo",
                   isModifiable: false))
        {
            using var res = await gym.TryPostFormAsync("/api/exercises", form);
            await res.ShouldBeSuccessAsync("creating strict ankle exercise");
            strictAnkleExerciseId = (await res.ReadJsonAsync()).GetGuid("id");
        }

        // 2. Ejercicio modificable sobre zona lesionada ("codo", isModifiable: true)
        Guid modifiableElbowExerciseId;
        using (var form = TrainingMedia.ExerciseForm(
                   "Extension de triceps en polea suave",
                   muscleGroup: "Triceps",
                   contraindications: "codo",
                   isModifiable: true))
        {
            using var res = await gym.TryPostFormAsync("/api/exercises", form);
            await res.ShouldBeSuccessAsync("creating modifiable elbow exercise");
            modifiableElbowExerciseId = (await res.ReadJsonAsync()).GetGuid("id");
        }

        // 3. Ejercicio seguro sin conflicto ("hombro", isModifiable: false)
        Guid safeShoulderExerciseId;
        using (var form = TrainingMedia.ExerciseForm(
                   "Elevacion frontal controlada",
                   muscleGroup: "Hombro",
                   contraindications: "hombro",
                   isModifiable: false))
        {
            using var res = await gym.TryPostFormAsync("/api/exercises", form);
            await res.ShouldBeSuccessAsync("creating safe shoulder exercise");
            safeShoulderExerciseId = (await res.ReadJsonAsync()).GetGuid("id");
        }

        // POST /api/routines rechaza (400 BadRequest) el ejercicio estricto que afecta "tobillo".
        using (var blocked = await gym.TryPostAsync("/api/routines", new
               {
                   memberId,
                   scope = "Semana",
                   exercises = new[]
                   {
                       new { exerciseId = strictAnkleExerciseId, sets = 3, reps = "10" }
                   }
               }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
            var errorText = await blocked.Content.ReadAsStringAsync();
            Assert.Contains("Saltos pliometricos estrictos", errorText);
            Assert.Contains("Tobillo", errorText);
        }

        // POST /api/routines permite (200 OK) el ejercicio modificable sobre "codo" SIN exigir notas,
        // y expone contraindications + isModifiable en los ejercicios de la rutina.
        var allowedModifiable = await gym.PostAsync("/api/routines", new
        {
            memberId,
            name = "Rutina adaptada",
            scope = "Dia",
            exercises = new[]
            {
                new { exerciseId = modifiableElbowExerciseId, sets = 3, reps = "12-15", notes = (string?)null }
            }
        });

        var modifiableLine = Assert.Single(allowedModifiable.GetProperty("exercises").EnumerateArray());
        Assert.Equal(modifiableElbowExerciseId, modifiableLine.GetGuid("exerciseId"));
        Assert.True(modifiableLine.GetProperty("isModifiable").GetBoolean());
        Assert.Equal(
            new[] { "codo" },
            modifiableLine.GetProperty("contraindications").EnumerateArray().Select(z => z.GetString()));

        // Y tambien llega al socio en /api/me/routines.
        using (var memberRoutinesRes = await memberClient.GetAsync("/api/me/routines"))
        {
            await memberRoutinesRes.ShouldBeSuccessAsync("reading member routines");
            var memberRoutines = await memberRoutinesRes.ReadJsonAsync();
            var memberLine = Assert.Single(
                Assert.Single(memberRoutines.EnumerateArray()).GetProperty("exercises").EnumerateArray());
            Assert.True(memberLine.GetProperty("isModifiable").GetBoolean());
            Assert.Equal(
                new[] { "codo" },
                memberLine.GetProperty("contraindications").EnumerateArray().Select(z => z.GetString()));
        }

        // POST /api/routines permite (200 OK) ejercicios sin conflicto con las zonas lesionadas del socio.
        var allowedSafe = await gym.PostAsync("/api/routines", new
        {
            memberId,
            name = "Rutina segura",
            scope = "Semana",
            exercises = new[]
            {
                new { exerciseId = safeShoulderExerciseId, sets = 4, reps = "10" }
            }
        });

        var safeLine = Assert.Single(allowedSafe.GetProperty("exercises").EnumerateArray());
        Assert.Equal(safeShoulderExerciseId, safeLine.GetGuid("exerciseId"));
        Assert.False(safeLine.GetProperty("isModifiable").GetBoolean());
        Assert.Equal(
            new[] { "hombro" },
            safeLine.GetProperty("contraindications").EnumerateArray().Select(z => z.GetString()));
    }
}
