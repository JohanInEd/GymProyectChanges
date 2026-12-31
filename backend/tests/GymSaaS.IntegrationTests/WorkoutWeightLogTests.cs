using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GymSaaS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El peso serie a serie: el socio apunta lo que movio en cada serie (40 kg en la primera, 45 en la
/// segunda), el entrenador puede sugerir con cuanto empezar, y despues ve dia por dia lo que se hizo.
/// Antes solo se podia marcar la serie: el peso no se pedia y, si llegaba, se guardaba uno por llamada.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class WorkoutWeightLogTests
{
    private readonly ApiFixture _fixture;

    public WorkoutWeightLogTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Each_set_keeps_its_own_weight_and_reps()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoSerie");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoSerie", sets: 3);

        await SaveAsync(context, new[] { Set(1, 40m, 10) });
        var session = await SaveAsync(context, new[] { Set(1, 40m, 10), Set(2, 45m, 8) });

        var sets = SetsOf(session, context.RoutineExerciseId);
        Assert.Equal(2, sets.Count);
        Assert.Equal((1, 40m, 10), sets[0]);
        Assert.Equal((2, 45m, 8), sets[1]);
    }

    [Fact]
    public async Task Correcting_a_done_set_changes_its_weight_and_unmarking_removes_it()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoCorrige");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoCorrige", sets: 3);

        await SaveAsync(context, new[] { Set(1, 40m, 10), Set(2, 45m, 8) });
        var session = await SaveAsync(context, new[] { Set(1, 42.5m, 10) });

        var sets = SetsOf(session, context.RoutineExerciseId);
        Assert.Equal((1, 42.5m, 10), Assert.Single(sets));
    }

    [Fact]
    public async Task Effort_and_pain_are_kept_for_the_exercise()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoEsfuerzo");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoEsfuerzo", sets: 2);

        await SaveAsync(context, new[] { Set(1, 20m, 12) }, rpe: 8, pain: true);
        // Marcar la siguiente serie sin repetir el esfuerzo no lo borra.
        var session = await SaveAsync(context, new[] { Set(1, 20m, 12), Set(2, 20m, 10) });

        var exercise = ExerciseOf(session, context.RoutineExerciseId);
        Assert.Equal(8, exercise.GetProperty("rpe").GetInt32());
        Assert.True(exercise.GetProperty("pain").GetBoolean());
    }

    [Theory]
    [InlineData(4, 40, 10, null)] // serie que no existe (la rutina manda 3)
    [InlineData(1, 501, 10, null)] // peso absurdo
    [InlineData(1, 40, 10, 11)] // esfuerzo fuera de 1-10
    public async Task Impossible_values_are_rejected(int setNumber, int weight, int reps, int? rpe)
    {
        using var gym = await _fixture.RegisterGymAsync("PesoInvalido");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoInvalido", sets: 3);

        using var response = await context.Member.PutAsJsonAsync(
            $"/api/me/workout/{context.RoutineExerciseId}/sets",
            new { sets = new[] { Set(setNumber, weight, reps) }, rpe },
            Json.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_member_cannot_log_weights_on_someone_elses_routine()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoAjeno");
        using var mine = await WorkoutContext.CreateAsync(_fixture, gym, "PesoMio", sets: 3);
        using var theirs = await WorkoutContext.CreateAsync(_fixture, gym, "PesoAjeno", sets: 3);

        using var response = await mine.Member.PutAsJsonAsync(
            $"/api/me/workout/{theirs.RoutineExerciseId}/sets",
            new { sets = new[] { Set(1, 40m, 10) } },
            Json.Options);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Today_shows_what_was_lifted_the_last_time()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoAnterior");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoAnterior", sets: 3);
        var lastTime = GymDay.Today.AddDays(-3);

        await using (var db = _fixture.Database.CreateInspectionContext())
        {
            var line = await db.RoutineExercises.IgnoreQueryFilters().SingleAsync(x => x.Id == context.RoutineExerciseId);
            foreach (var (number, weight) in new[] { (1, 50m), (2, 55m) })
            {
                db.WorkoutSets.Add(new WorkoutSet
                {
                    Id = Guid.NewGuid(),
                    TenantId = line.TenantId,
                    MemberId = context.MemberId,
                    RoutineExerciseId = line.Id,
                    Date = lastTime,
                    SetNumber = number,
                    WeightKg = weight,
                    Reps = 8,
                    CompletedAt = GymDay.StartOf(lastTime).AddHours(18)
                });
            }

            await db.SaveChangesAsync();
            var exerciseId = line.ExerciseId;

            var session = await context.ReadSessionAsync();
            var previous = Assert.Single(session.GetProperty("previous").EnumerateArray());
            Assert.Equal(exerciseId, previous.GetGuid("exerciseId"));
            Assert.Equal(lastTime, DateOnly.Parse(previous.GetProperty("date").GetString()!));
            Assert.Equal(new[] { 50m, 55m }, previous.GetProperty("sets").EnumerateArray().Select(s => s.GetProperty("weightKg").GetDecimal()));
        }
    }

    [Fact]
    public async Task The_trainer_sets_a_suggested_weight_on_the_routine()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoSugerido");
        var member = await gym.CreateMemberAsync("Con Sugerencia");
        var exerciseId = await gym.CreateExerciseAsync($"Press {Guid.NewGuid():N}");

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId = member,
            scope = "Dia",
            startDate = GymDay.Today,
            exercises = new[] { new { exerciseId, sets = 3, reps = "10", targetWeightKg = 42.5m } }
        });

        var line = Assert.Single(routine.GetProperty("exercises").EnumerateArray());
        Assert.Equal(42.5m, line.GetProperty("targetWeightKg").GetDecimal());
    }

    [Fact]
    public async Task The_routine_says_what_equipment_each_exercise_uses()
    {
        // La pantalla del socio no pide peso en una plancha y arranca el "+" en la barra vacia: para eso
        // necesita saber con que se hace cada ejercicio.
        using var gym = await _fixture.RegisterGymAsync("PesoMaterial");
        var member = await gym.CreateMemberAsync("Con Material");
        using var form = TrainingMedia.ExerciseForm($"Sentadilla {Guid.NewGuid():N}", "Pierna");
        form.Add(new StringContent("Barra"), "EquipmentCategory");
        using var created = await gym.TryPostFormAsync("/api/exercises", form);
        await created.ShouldBeSuccessAsync("creating a barbell exercise");
        var exerciseId = (await created.ReadJsonAsync()).GetGuid("id");

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId = member,
            scope = "Dia",
            startDate = GymDay.Today,
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        var line = Assert.Single(routine.GetProperty("exercises").EnumerateArray());
        Assert.Equal("Barra", line.GetProperty("equipmentCategory").GetString());
    }

    [Fact]
    public async Task The_trainer_sees_each_set_and_the_progression()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoEntrenador");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoEntrenador", sets: 3);
        await SaveAsync(context, new[] { Set(1, 40m, 10), Set(2, 45m, 8) }, rpe: 7);

        var log = await gym.GetAsync($"/api/routines/log?memberId={context.MemberId}");

        var day = Assert.Single(log.GetProperty("sessions").EnumerateArray());
        var exercise = Assert.Single(day.GetProperty("exercises").EnumerateArray());
        Assert.Equal(3, exercise.GetProperty("prescribedSets").GetInt32());
        Assert.Equal(7, exercise.GetProperty("rpe").GetInt32());
        Assert.Equal(new[] { 40m, 45m }, exercise.GetProperty("sets").EnumerateArray().Select(s => s.GetProperty("weightKg").GetDecimal()));

        var progression = Assert.Single(log.GetProperty("progression").EnumerateArray());
        Assert.Equal(45m, progression.GetProperty("bestWeightKg").GetDecimal());
        // Volumen = 40x10 + 45x8.
        Assert.Equal(760m, Assert.Single(progression.GetProperty("points").EnumerateArray()).GetProperty("volumeKg").GetDecimal());
    }

    [Fact]
    public async Task A_trainer_only_sees_the_log_of_their_own_members()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoAsignado");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoAsignado", sets: 3);
        await SaveAsync(context, new[] { Set(1, 40m, 10) });

        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");
        using (var notAssigned = await trainer.GetAsync($"/api/routines/log?memberId={context.MemberId}"))
        {
            Assert.Equal(HttpStatusCode.NotFound, notAssigned.StatusCode);
        }

        var trainerId = (await gym.GetAsync("/api/staff")).EnumerateArray()
            .Single(s => s.GetProperty("role").GetString() == "trainer").GetGuid("id");
        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { context.MemberId } });

        using var assigned = await trainer.GetAsync($"/api/routines/log?memberId={context.MemberId}");
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
    }

    // ---- helpers ------------------------------------------------------------------------------

    private static object Set(int setNumber, decimal weightKg, int reps) => new { setNumber, weightKg, reps };

    private static async Task<JsonElement> SaveAsync(WorkoutContext context, object[] sets, int? rpe = null, bool? pain = null)
    {
        using var response = await context.Member.PutAsJsonAsync(
            $"/api/me/workout/{context.RoutineExerciseId}/sets",
            new { sets, rpe, pain },
            Json.Options);
        await response.ShouldBeSuccessAsync("saving workout sets");
        return await response.ReadJsonAsync();
    }

    private static JsonElement ExerciseOf(JsonElement session, Guid routineExerciseId) =>
        session.GetProperty("exercises").EnumerateArray().Single(e => e.GetGuid("routineExerciseId") == routineExerciseId);

    private static List<(int, decimal, int)> SetsOf(JsonElement session, Guid routineExerciseId) =>
        ExerciseOf(session, routineExerciseId).GetProperty("sets").EnumerateArray()
            .Select(s => (s.GetProperty("setNumber").GetInt32(), s.GetProperty("weightKg").GetDecimal(), s.GetProperty("reps").GetInt32()))
            .ToList();
}
