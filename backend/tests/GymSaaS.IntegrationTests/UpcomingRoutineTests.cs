using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El proximo entrenamiento: el socio ve lo que su entrenador le asigno para los proximos dias, pero
/// solo como lectura. Antes una rutina de manana no le llegaba hasta manana, y en un dia de descanso la
/// app le decia que no tenia rutina asignada.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class UpcomingRoutineTests
{
    private readonly ApiFixture _fixture;

    public UpcomingRoutineTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task The_member_sees_the_next_week_but_not_today_or_later()
    {
        using var gym = await _fixture.RegisterGymAsync("Proximo");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Proximo", sets: 3);
        var tomorrow = await AssignDayAsync(gym, context.MemberId, GymDay.Today.AddDays(1));
        var later = await AssignDayAsync(gym, context.MemberId, GymDay.Today.AddDays(10));

        var upcoming = await ReadRoutinesAsync(context, "/api/me/routines/upcoming");
        var current = await ReadRoutinesAsync(context, "/api/me/routines");

        // Manana si; dentro de diez dias todavia no, y la de hoy se queda en su endpoint.
        Assert.Equal(new[] { tomorrow.RoutineId }, upcoming);
        Assert.DoesNotContain(later.RoutineId, upcoming);
        Assert.DoesNotContain(tomorrow.RoutineId, current);
    }

    [Fact]
    public async Task An_exercise_for_tomorrow_cannot_be_logged_today()
    {
        using var gym = await _fixture.RegisterGymAsync("ProximoMarca");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "ProximoMarca", sets: 3);
        var tomorrow = await AssignDayAsync(gym, context.MemberId, GymDay.Today.AddDays(1));

        using var sets = await context.Member.PutAsJsonAsync(
            $"/api/me/workout/{tomorrow.RoutineExerciseId}/sets",
            new { sets = new[] { new { setNumber = 1, weightKg = 40m, reps = 10 } } },
            Json.Options);
        using var legacy = await context.Member.PutAsJsonAsync(
            $"/api/me/workout/{tomorrow.RoutineExerciseId}",
            new { completedSets = 1 },
            Json.Options);

        Assert.Equal(HttpStatusCode.BadRequest, sets.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, legacy.StatusCode);

        // Lo de hoy se sigue marcando igual.
        using var today = await context.Member.PutAsJsonAsync(
            $"/api/me/workout/{context.RoutineExerciseId}/sets",
            new { sets = new[] { new { setNumber = 1, weightKg = 40m, reps = 10 } } },
            Json.Options);
        await today.ShouldBeSuccessAsync("logging today's exercise");
    }

    private static async Task<(Guid RoutineId, Guid RoutineExerciseId)> AssignDayAsync(
        GymSession gym, Guid memberId, DateOnly day)
    {
        var exerciseId = await gym.CreateExerciseAsync($"Proximo {Guid.NewGuid():N}");
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Dia",
            startDate = day,
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        var line = Assert.Single(routine.GetProperty("exercises").EnumerateArray());
        return (routine.GetGuid("id"), line.GetGuid("id"));
    }

    private static async Task<List<Guid>> ReadRoutinesAsync(WorkoutContext context, string url)
    {
        using var response = await context.Member.GetAsync(url);
        await response.ShouldBeSuccessAsync($"reading {url}");
        var body = await response.ReadJsonAsync();
        return body.EnumerateArray().Select(r => r.GetGuid("id")).ToList();
    }
}
