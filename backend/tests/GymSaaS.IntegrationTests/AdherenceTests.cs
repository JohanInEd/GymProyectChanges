using System.Net;
using System.Text.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// La adherencia: cuanto de lo prescrito esta cumpliendo cada socio.
/// <para>
/// Es la mitad del registro de entrenamiento que el gimnasio ve. Lo que se prueba aqui es sobre todo
/// la cuenta — que lo asignado sale de los dias de la rutina y no de su periodo, que dos rutinas
/// vigentes suman, y que el porcentaje no miente cuando el socio marca de mas— y que la consulta no
/// se trae los bytes de la multimedia por el camino.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AdherenceTests
{
    private readonly ApiFixture _fixture;

    public AdherenceTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_member_who_did_nothing_shows_zero_against_what_was_assigned()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaCero");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Cero", sets: 4);

        var row = await AdherenceOfAsync(gym, context.MemberId);

        Assert.Equal(4, row.GetProperty("assignedSets").GetInt32());
        Assert.Equal(0, row.GetProperty("completedSets").GetInt32());
        Assert.Equal(0, row.GetProperty("adherencePercent").GetInt32());
        Assert.Equal(1, row.GetProperty("assignedDays").GetInt32());
        Assert.Equal(0, row.GetProperty("trainedDays").GetInt32());
        // Nunca entreno en la ventana, asi que no hay "hace cuanto": null y no un 0 que se leeria como
        // "entreno hoy", que es exactamente lo contrario.
        Assert.Equal(JsonValueKind.Null, row.GetProperty("lastWorkoutDate").ValueKind);
        Assert.Equal(JsonValueKind.Null, row.GetProperty("daysSinceLastWorkout").ValueKind);
    }

    [Fact]
    public async Task Marked_sets_move_the_percentage()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaMedia");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Media", sets: 4);

        await context.MarkAsync(2);

        var row = await AdherenceOfAsync(gym, context.MemberId);

        Assert.Equal(4, row.GetProperty("assignedSets").GetInt32());
        Assert.Equal(2, row.GetProperty("completedSets").GetInt32());
        Assert.Equal(50, row.GetProperty("adherencePercent").GetInt32());
        Assert.Equal(1, row.GetProperty("trainedDays").GetInt32());
        Assert.Equal(0, row.GetProperty("daysSinceLastWorkout").GetInt32());
    }

    [Fact]
    public async Task Two_current_routines_both_count_towards_the_same_total()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaDosRutinas");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "DosRutinas", sets: 3);

        // "Hoy toca pierna" encima del plan: el socio tiene dos rutinas vigentes y las dos le suman
        // trabajo. Contar solo una le daria un porcentaje inflado.
        var extraExerciseId = await gym.CreateExerciseAsync($"Extra {Guid.NewGuid():N}");
        await gym.PostAsync("/api/routines", new
        {
            memberId = context.MemberId,
            scope = "Dia",
            startDate = GymDay.Today,
            name = "Hoy toca pierna",
            exercises = new[] { new { exerciseId = extraExerciseId, sets = 5, reps = "10" } }
        });

        var row = await AdherenceOfAsync(gym, context.MemberId);

        Assert.Equal(8, row.GetProperty("assignedSets").GetInt32());
    }

    [Fact]
    public async Task Overshooting_never_reports_more_than_a_hundred_percent()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaTope");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Tope", sets: 3);

        await context.MarkAsync(3);

        var row = await AdherenceOfAsync(gym, context.MemberId);

        // Se puede superar lo asignado (marcar no exige que el ejercicio tocara hoy), asi que el
        // porcentaje se recorta. Los brutos se publican sin recortar al lado para que la diferencia se
        // pueda ver en lugar de quedar escondida en un 100%.
        Assert.Equal(100, row.GetProperty("adherencePercent").GetInt32());
        Assert.Equal(3, row.GetProperty("completedSets").GetInt32());
    }

    [Fact]
    public async Task A_routine_outside_the_window_is_not_counted()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaVentana");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Ventana", sets: 3);

        // Una rutina de hace tres meses no puede aparecer en "esta semana".
        var oldExerciseId = await gym.CreateExerciseAsync($"Antiguo {Guid.NewGuid():N}");
        await gym.PostAsync("/api/routines", new
        {
            memberId = context.MemberId,
            scope = "Dia",
            startDate = GymDay.Today.AddDays(-90),
            exercises = new[] { new { exerciseId = oldExerciseId, sets = 9, reps = "10" } }
        });

        var row = await AdherenceOfAsync(gym, context.MemberId, days: 7);

        Assert.Equal(3, row.GetProperty("assignedSets").GetInt32());
    }

    [Fact]
    public async Task The_window_is_clamped_and_never_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaRecorte");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Recorte", sets: 3);

        // Un numero absurdo en la URL no deja al entrenador con la pantalla vacia; se recorta.
        foreach (var days in new[] { 0, -5, 99999 })
        {
            using var response = await gym.TryGetAsync($"/api/routines/adherence?days={days}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Filtering_by_trainer_uses_the_members_trainer()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaMisClientes");

        var trainerId = await gym.CreateStaffAsync("trainer");
        using var mine = await WorkoutContext.CreateAsync(_fixture, gym, "Mio", sets: 3);
        using var other = await WorkoutContext.CreateAsync(_fixture, gym, "Ajeno", sets: 3);

        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { mine.MemberId } });

        var rows = (await gym.GetAsync($"/api/routines/adherence?trainerId={trainerId}"))
            .EnumerateArray()
            .ToList();

        // "Solo mis clientes": el socio sin entrenador no sale, aunque su rutina la firmara el mismo
        // propietario que la del otro.
        Assert.Single(rows);
        Assert.Equal(mine.MemberId, rows[0].GetGuid("memberId"));
        Assert.Equal(trainerId, rows[0].GetGuid("trainerId"));
    }

    [Fact]
    public async Task One_gyms_adherence_never_includes_another_gyms_members()
    {
        using var alfa = await _fixture.RegisterGymAsync("AdherenciaAlfa");
        using var beta = await _fixture.RegisterGymAsync("AdherenciaBeta");

        using var alfaContext = await WorkoutContext.CreateAsync(_fixture, alfa, "Alfa", sets: 3);
        using var betaContext = await WorkoutContext.CreateAsync(_fixture, beta, "Beta", sets: 3);

        await betaContext.MarkAsync(3);

        var rows = (await alfa.GetAsync("/api/routines/adherence")).EnumerateArray().ToList();

        Assert.DoesNotContain(rows, r => r.GetGuid("memberId") == betaContext.MemberId);
        Assert.Contains(rows, r => r.GetGuid("memberId") == alfaContext.MemberId);
    }

    [Fact]
    public async Task Reception_cannot_read_the_adherence()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaRecepcion");
        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");

        using var response = await reception.GetAsync("/api/routines/adherence");

        // Misma politica que el resto de rutinas (TrainingAuthor): quien no puede prescribir tampoco
        // tiene por que leer el seguimiento de salud de nadie.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_member_cannot_read_the_adherence_of_the_gym()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaSocio");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Socio", sets: 3);

        using var response = await context.Member.GetAsync("/api/routines/adherence");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Reading_the_adherence_never_reads_the_media_bytes()
    {
        using var gym = await _fixture.RegisterGymAsync("AdherenciaSinMedia");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "SinMedia", sets: 3);

        await context.MarkAsync(2);

        // La misma trampa que ya tiene pinchada RoutineReadService, y aqui importa mas: esta consulta
        // recorre TODAS las rutinas del gimnasio en la ventana, asi que un Include de mas convertiria
        // una tabla de porcentajes en cientos de megas leidos de Postgres. Sin SqlRecorder esto seria
        // un falso negativo: la respuesta es identica con o sin los bytes.
        IReadOnlyList<string> executed;
        using (_fixture.Factory.Sql.Record())
        {
            await gym.GetAsync("/api/routines/adherence");
            executed = _fixture.Factory.Sql.Commands;
        }

        Assert.NotEmpty(executed);

        var offenders = executed
            .Where(sql => sql.Contains("\"Bytes\"", StringComparison.Ordinal)
                || sql.Contains("ExerciseMedia", StringComparison.Ordinal))
            .ToList();

        Assert.True(
            offenders.Count == 0,
            "La consulta de adherencia toco la multimedia:\n  " + string.Join("\n  ", offenders));
    }

    // ---- helpers ------------------------------------------------------------------------------

    private static async Task<JsonElement> AdherenceOfAsync(GymSession gym, Guid memberId, int days = 7)
    {
        var rows = await gym.GetAsync($"/api/routines/adherence?days={days}");
        return rows.EnumerateArray().Single(r => r.GetGuid("memberId") == memberId);
    }
}
