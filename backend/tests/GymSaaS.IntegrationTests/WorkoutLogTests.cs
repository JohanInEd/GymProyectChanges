using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GymSaaS.Domain.Common;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El registro de entrenamiento (especificacion 4.6): lo que el socio marca como hecho.
/// <para>
/// Es la tabla que convierte la adherencia en algo que se puede preguntar. Hasta que existio, lo
/// marcado vivia en el <c>localStorage</c> del telefono del socio, asi que no habia nada que probar —
/// ni nada que el entrenador pudiera ver.
/// </para>
/// <para>
/// Lo que se cubre aqui es lo que no se ve leyendo el codigo: que marcar es <i>idempotente</i> (la
/// pantalla manda el total, no un incremento, precisamente para que repetir no sume), que corregirse
/// hacia atras borra las series de mas, y sobre todo que un socio no puede registrar series contra la
/// rutina de otro — que el filtro por tenant <b>no</b> impide, porque los dos socios son del mismo
/// gimnasio y sus filas son mutuamente legibles.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class WorkoutLogTests
{
    private readonly ApiFixture _fixture;

    public WorkoutLogTests(ApiFixture fixture) => _fixture = fixture;

    // ---- marcar y corregirse ------------------------------------------------------------------

    [Fact]
    public async Task Marking_sets_is_what_the_member_reads_back()
    {
        using var gym = await _fixture.RegisterGymAsync("MarcaSeries");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Basicas", sets: 4);

        await context.MarkAsync(2);

        var session = await context.ReadSessionAsync();

        Assert.Equal(2, ProgressOf(session, context.RoutineExerciseId));
        // El cronometro de la pantalla arranca con la primera serie, asi que el servidor tiene que
        // decir desde cuando entrena.
        Assert.NotEqual(JsonValueKind.Null, session.GetProperty("startedAt").ValueKind);
        // El dia de la sesion es el del gimnasio y no el de UTC: a partir de las 19:00 en Colombia los
        // dos difieren, y con el de UTC el entrenamiento de la tarde se archivaba en el dia siguiente.
        Assert.Equal(GymDay.Today, DateOnly.Parse(session.GetProperty("date").GetString()!));
    }

    [Fact]
    public async Task Marking_the_same_number_twice_does_not_add_sets()
    {
        using var gym = await _fixture.RegisterGymAsync("MarcaIdempotente");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Repetidas", sets: 4);

        await context.MarkAsync(3);
        await context.MarkAsync(3);
        await context.MarkAsync(3);

        // La razon de que la peticion mande el total y no "suma una": dos toques rapidos, un reintento
        // de la red o la app abierta en dos sitios darian nueve series de las cuatro que hay.
        var session = await context.ReadSessionAsync();
        Assert.Equal(3, ProgressOf(session, context.RoutineExerciseId));
    }

    [Fact]
    public async Task Going_back_removes_the_sets_above()
    {
        using var gym = await _fixture.RegisterGymAsync("MarcaAtras");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Corregidas", sets: 4);

        await context.MarkAsync(4);
        // "Voy por la 2, no por la 4": tocar una serie ya marcada vuelve a antes de ella.
        await context.MarkAsync(2);

        var session = await context.ReadSessionAsync();
        Assert.Equal(2, ProgressOf(session, context.RoutineExerciseId));
    }

    [Fact]
    public async Task Marking_zero_clears_the_exercise()
    {
        using var gym = await _fixture.RegisterGymAsync("MarcaCero");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "ACero", sets: 3);

        await context.MarkAsync(3);
        await context.MarkAsync(0);

        var session = await context.ReadSessionAsync();

        Assert.Equal(0, ProgressOf(session, context.RoutineExerciseId));
        // Sin series no hay sesion, asi que tampoco hay hora de inicio: el cronometro vuelve a cero en
        // lugar de seguir contando desde un entrenamiento que se deshizo.
        Assert.Equal(JsonValueKind.Null, session.GetProperty("startedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, session.GetProperty("lastSetAt").ValueKind);
    }

    [Fact]
    public async Task A_finished_session_keeps_the_time_of_its_last_set()
    {
        using var gym = await _fixture.RegisterGymAsync("UltimaSerie");
        using var context = await WorkoutContext.CreateAsync(
            _fixture, gym, "Final", sets: 3, exerciseCount: 2);

        await context.MarkAsync(3);
        await context.MarkAsync(3, context.SecondRoutineExerciseId);

        var finished = await context.ReadSessionAsync();
        var startedAt = finished.GetProperty("startedAt").GetDateTimeOffset();
        var lastSetAt = finished.GetProperty("lastSetAt").GetDateTimeOffset();
        Assert.True(lastSetAt >= startedAt);

        // Es lo que la pantalla usa como final del cronometro: leer la sesion mas tarde (volver a la
        // pestana, recargar, abrirla en otro telefono) tiene que devolver la misma hora, no "ahora".
        await Task.Delay(50);
        var later = await context.ReadSessionAsync();
        Assert.Equal(lastSetAt, later.GetProperty("lastSetAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Resetting_clears_every_exercise_of_the_day()
    {
        using var gym = await _fixture.RegisterGymAsync("ReinicioDia");
        using var context = await WorkoutContext.CreateAsync(
            _fixture, gym, "Reinicio", sets: 3, exerciseCount: 2);

        await context.MarkAsync(3);
        await context.MarkAsync(2, context.SecondRoutineExerciseId);

        using var reset = await context.Member.DeleteAsync("/api/me/workout");
        await reset.ShouldBeSuccessAsync("resetting the workout");

        var session = await context.ReadSessionAsync();

        // Un solo endpoint y no una llamada por ejercicio: reiniciar con N peticiones puede fallar a la
        // mitad y dejar media sesion borrada, que es un estado que el socio no pidio.
        Assert.Equal(0, ProgressOf(session, context.RoutineExerciseId));
        Assert.Equal(0, ProgressOf(session, context.SecondRoutineExerciseId));
    }

    [Fact]
    public async Task The_weight_lands_on_the_set_that_was_just_finished()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoUltimaSerie");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "ConPeso", sets: 4);

        await context.MarkAsync(3, weightKg: 82.5m, reps: 8);

        var exercise = ExerciseOf(await context.ReadSessionAsync(), context.RoutineExerciseId);

        // Tocar la serie 3 marca tambien la 1 y la 2. Ponerles a esas el peso que se acaba de mover
        // seria inventar dos registros que nadie apunto, asi que solo lo lleva la ultima — que es la
        // que la pantalla podra proponer la proxima vez.
        Assert.Equal(82.5m, exercise.GetProperty("lastWeightKg").GetDecimal());
        Assert.Equal(8, exercise.GetProperty("lastReps").GetInt32());
    }

    // ---- lo que no se acepta ------------------------------------------------------------------

    [Fact]
    public async Task More_sets_than_the_trainer_prescribed_are_refused()
    {
        using var gym = await _fixture.RegisterGymAsync("SeriesDeMas");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Tope", sets: 3);

        using var response = await context.TryMarkAsync(4);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_absurd_weight_is_refused()
    {
        using var gym = await _fixture.RegisterGymAsync("PesoAbsurdo");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "PesoMalo", sets: 3);

        // Un cero de mas al teclear. Se rechaza porque despues aparece en una grafica de progreso que el
        // socio no tiene forma de corregir.
        using var response = await context.TryMarkAsync(1, weightKg: WorkoutRules.MaxWeightKg + 1);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- de quien es cada serie ---------------------------------------------------------------

    [Fact]
    public async Task A_member_cannot_mark_sets_on_another_members_routine()
    {
        using var gym = await _fixture.RegisterGymAsync("RutinaAjena");

        using var mine = await WorkoutContext.CreateAsync(_fixture, gym, "Propias", sets: 3);
        using var theirs = await WorkoutContext.CreateAsync(_fixture, gym, "Ajenas", sets: 3);

        // 🔴 El caso que el filtro por tenant NO cubre: los dos socios son del mismo gimnasio, asi que
        // la fila es perfectamente legible y solo la comprobacion explicita del controlador lo impide.
        using var response = await mine.TryMarkAsync(2, theirs.RoutineExerciseId);

        // 404 y no 403: distinguirlos confirmaria que ese id existe.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        Assert.Equal(0, ProgressOf(await theirs.ReadSessionAsync(), theirs.RoutineExerciseId));
    }

    [Fact]
    public async Task A_member_from_another_gym_cannot_mark_sets()
    {
        using var alfa = await _fixture.RegisterGymAsync("EntrenoAlfa");
        using var beta = await _fixture.RegisterGymAsync("EntrenoBeta");

        using var alfaContext = await WorkoutContext.CreateAsync(_fixture, alfa, "Alfa", sets: 3);
        using var betaContext = await WorkoutContext.CreateAsync(_fixture, beta, "Beta", sets: 3);

        using var response = await betaContext.TryMarkAsync(2, alfaContext.RoutineExerciseId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task One_members_workout_never_shows_up_in_anothers()
    {
        using var gym = await _fixture.RegisterGymAsync("SesionesSeparadas");

        using var first = await WorkoutContext.CreateAsync(_fixture, gym, "Uno", sets: 3);
        using var second = await WorkoutContext.CreateAsync(_fixture, gym, "Dos", sets: 3);

        await first.MarkAsync(3);

        var otherSession = await second.ReadSessionAsync();

        Assert.Empty(otherSession.GetProperty("exercises").EnumerateArray());
    }

    // ---- la frontera de rol -------------------------------------------------------------------

    [Fact]
    public async Task Staff_cannot_reach_the_member_workout_endpoints()
    {
        using var gym = await _fixture.RegisterGymAsync("PersonalFuera");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Personal", sets: 3);

        // El propietario del gimnasio no puede marcarle series a nadie: /api/me es del socio y de nadie
        // mas. Una prueba entre gimnasios no atraparia esto, porque comparten tenant.
        using var read = await gym.TryGetAsync("/api/me/workout");
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);

        using var write = await gym.TryPutAsync(
            $"/api/me/workout/{context.RoutineExerciseId}", new { completedSets = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);

        using var reset = await gym.TryDeleteAsync("/api/me/workout");
        Assert.Equal(HttpStatusCode.Forbidden, reset.StatusCode);
    }

    [Fact]
    public async Task Marking_sets_needs_a_token()
    {
        using var gym = await _fixture.RegisterGymAsync("SinToken");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "SinToken", sets: 3);

        using var anonymous = _fixture.CreateAnonymousClient();
        using var response = await anonymous.PutAsJsonAsync(
            $"/api/me/workout/{context.RoutineExerciseId}", new { completedSets = 1 }, Json.Options);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---- helpers ------------------------------------------------------------------------------

    private static JsonElement ExerciseOf(JsonElement session, Guid routineExerciseId) =>
        session.GetProperty("exercises")
            .EnumerateArray()
            .Single(x => x.GetGuid("routineExerciseId") == routineExerciseId);

    /// <summary>Por que serie va, o 0 si el ejercicio no aparece en la sesion.</summary>
    private static int ProgressOf(JsonElement session, Guid routineExerciseId)
    {
        var match = session.GetProperty("exercises")
            .EnumerateArray()
            .Where(x => x.GetGuid("routineExerciseId") == routineExerciseId)
            .ToList();

        return match.Count == 0 ? 0 : match[0].GetProperty("completedSets").GetInt32();
    }
}

/// <summary>
/// Un socio con cuenta de app y una rutina para hoy, que es el minimo con el que se puede marcar una
/// serie. Monta bastantes piezas (socio, acceso, login, ejercicio, rutina) y todas las pruebas de este
/// archivo necesitan las mismas.
/// </summary>
internal sealed class WorkoutContext : IDisposable
{
    private const string MemberPassword = "SocioPassword123!";

    private WorkoutContext(HttpClient member, Guid memberId, IReadOnlyList<Guid> routineExerciseIds)
    {
        Member = member;
        MemberId = memberId;
        RoutineExerciseIds = routineExerciseIds;
    }

    public HttpClient Member { get; }

    public Guid MemberId { get; }

    public IReadOnlyList<Guid> RoutineExerciseIds { get; }

    public Guid RoutineExerciseId => RoutineExerciseIds[0];

    public Guid SecondRoutineExerciseId => RoutineExerciseIds[1];

    public static async Task<WorkoutContext> CreateAsync(
        ApiFixture fixture,
        GymSession gym,
        string label,
        int sets,
        int exerciseCount = 1)
    {
        var email = $"{Guid.NewGuid():N}@socios.test";

        var created = await gym.PostAsync("/api/members", new
        {
            fullName = $"Socio {label}",
            email,
            phone = "3001234567",
            gender = "F",
            age = 30,
            planName = "Mensual",
            subscriptionValue = 100_000m,
            startDate = GymDay.Today
        });

        var memberId = created.GetGuid("memberId");
        await gym.PostAsync($"/api/members/{memberId}/access", new { password = MemberPassword });

        var exercises = new List<object>();
        for (var index = 0; index < exerciseCount; index++)
        {
            var exerciseId = await gym.CreateExerciseAsync($"Ejercicio {label} {index} {Guid.NewGuid():N}");
            exercises.Add(new { exerciseId, sets, reps = "10" });
        }

        // De hoy, para que este vigente: el servidor decide "hoy" en UTC, igual que al marcar.
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Dia",
            startDate = GymDay.Today,
            exercises
        });

        var routineExerciseIds = routine.GetProperty("exercises")
            .EnumerateArray()
            .Select(x => x.GetGuid("id"))
            .ToList();

        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString();

        using var anonymous = fixture.CreateAnonymousClient();
        using var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password = MemberPassword, gymCode = code }, Json.Options);

        await login.ShouldBeSuccessAsync($"logging in member '{label}'");
        var token = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return new WorkoutContext(client, memberId, routineExerciseIds);
    }

    public async Task<JsonElement> ReadSessionAsync()
    {
        using var response = await Member.GetAsync("/api/me/workout");
        await response.ShouldBeSuccessAsync("reading the workout session");
        return await response.ReadJsonAsync();
    }

    public async Task MarkAsync(
        int completedSets,
        Guid? routineExerciseId = null,
        decimal? weightKg = null,
        int? reps = null)
    {
        using var response = await TryMarkAsync(completedSets, routineExerciseId, weightKg, reps);
        await response.ShouldBeSuccessAsync($"marking {completedSets} sets");
    }

    public Task<HttpResponseMessage> TryMarkAsync(
        int completedSets,
        Guid? routineExerciseId = null,
        decimal? weightKg = null,
        int? reps = null) =>
        Member.PutAsJsonAsync(
            $"/api/me/workout/{routineExerciseId ?? RoutineExerciseId}",
            new { completedSets, weightKg, reps },
            Json.Options);

    public void Dispose() => Member.Dispose();
}
