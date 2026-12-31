using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GymSaaS.Domain.Common;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Las rutinas y la relacion socio-entrenador (modulos 6 y 8.2 de la especificacion).
/// <para>
/// Cubre lo que no se ve leyendo el codigo: que la asignacion de entrenador ahora <i>persiste</i> (era
/// estado en memoria del navegador), que el entrenador tiene que ser un usuario real del gimnasio con
/// ese rol, que las fechas del periodo las calcula el servidor y no la peticion, y que el socio solo
/// alcanza su propia rutina.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class RoutineTests
{
    private readonly ApiFixture _fixture;

    public RoutineTests(ApiFixture fixture) => _fixture = fixture;

    // ---- la asignacion de entrenador ----------------------------------------------------------

    [Fact]
    public async Task An_assigned_trainer_survives_the_request_that_assigned_it()
    {
        using var gym = await _fixture.RegisterGymAsync("AsignaEntrenador");
        var trainerId = await gym.CreateStaffAsync("trainer");
        var memberId = await gym.CreateMemberAsync("Laura Rojas");

        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { memberId } });

        // Esto es la razon de ser del cambio: antes la asignacion vivia en useState y se perdia al
        // recargar, asi que una segunda peticion no la veia.
        var members = await gym.GetAsync("/api/members");
        var member = members.EnumerateArray().Single(m => m.GetGuid("memberId") == memberId);

        Assert.Equal(trainerId, member.GetGuid("trainerId"));
        Assert.False(string.IsNullOrWhiteSpace(member.GetProperty("trainerName").GetString()));
    }

    [Fact]
    public async Task Assigning_with_no_trainer_clears_it()
    {
        using var gym = await _fixture.RegisterGymAsync("QuitaEntrenador");
        var trainerId = await gym.CreateStaffAsync("trainer");
        var memberId = await gym.CreateMemberAsync("Mario Gomez");

        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { memberId } });
        await gym.PostAsync("/api/members/trainer", new { trainerId = (Guid?)null, memberIds = new[] { memberId } });

        var member = (await gym.GetAsync("/api/members"))
            .EnumerateArray()
            .Single(m => m.GetGuid("memberId") == memberId);

        Assert.Equal(JsonValueKind.Null, member.GetProperty("trainerId").ValueKind);
    }

    [Fact]
    public async Task Only_a_user_with_the_trainer_role_can_be_assigned()
    {
        using var gym = await _fixture.RegisterGymAsync("SoloEntrenadores");
        var receptionId = await gym.CreateStaffAsync("reception");
        var memberId = await gym.CreateMemberAsync("Ana Diaz");

        using var response = await gym.TryPostAsync(
            "/api/members/trainer", new { trainerId = receptionId, memberIds = new[] { memberId } });

        // El gimnasio pidio ver "solo los entrenadores que el administrador registra". Si cualquier
        // usuario valiera, la lista de la pantalla y lo que la columna acepta dirian cosas distintas.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_trainer_from_another_gym_cannot_be_assigned()
    {
        using var alfa = await _fixture.RegisterGymAsync("EntrenadorAlfa");
        using var beta = await _fixture.RegisterGymAsync("EntrenadorBeta");

        var betaTrainerId = await beta.CreateStaffAsync("trainer");
        var alfaMemberId = await alfa.CreateMemberAsync("Socio Alfa");

        using var response = await alfa.TryPostAsync(
            "/api/members/trainer", new { trainerId = betaTrainerId, memberIds = new[] { alfaMemberId } });

        // Users no tiene filtro por tenant, asi que este 400 lo produce la condicion explicita del
        // controlador. Sin ella, el id de otro gimnasio quedaria guardado en la columna.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_member_from_another_gym_is_never_touched()
    {
        using var alfa = await _fixture.RegisterGymAsync("SocioAjenoAlfa");
        using var beta = await _fixture.RegisterGymAsync("SocioAjenoBeta");

        var alfaTrainerId = await alfa.CreateStaffAsync("trainer");
        var betaMemberId = await beta.CreateMemberAsync("Socio Beta");

        using var response = await alfa.TryPostAsync(
            "/api/members/trainer", new { trainerId = alfaTrainerId, memberIds = new[] { betaMemberId } });

        Assert.True(response.StatusCode.IsBlocked(), $"Expected the call to be blocked but got {response.StatusCode}.");

        var betaMember = (await beta.GetAsync("/api/members"))
            .EnumerateArray()
            .Single(m => m.GetGuid("memberId") == betaMemberId);

        Assert.Equal(JsonValueKind.Null, betaMember.GetProperty("trainerId").ValueKind);
    }

    [Fact]
    public async Task Nothing_is_assigned_when_one_member_of_the_batch_is_not_reachable()
    {
        using var alfa = await _fixture.RegisterGymAsync("LoteAtomicoAlfa");
        using var beta = await _fixture.RegisterGymAsync("LoteAtomicoBeta");

        var trainerId = await alfa.CreateStaffAsync("trainer");
        var mine = await alfa.CreateMemberAsync("Socio Propio");
        var theirs = await beta.CreateMemberAsync("Socio Ajeno");

        using var response = await alfa.TryPostAsync(
            "/api/members/trainer", new { trainerId, memberIds = new[] { mine, theirs } });

        Assert.True(response.StatusCode.IsBlocked(), $"Expected the call to be blocked but got {response.StatusCode}.");

        // Media seleccion asignada seria peor que ninguna: la pantalla marca N miembros y espera que
        // el resultado sea todo o nada.
        var member = (await alfa.GetAsync("/api/members"))
            .EnumerateArray()
            .Single(m => m.GetGuid("memberId") == mine);

        Assert.Equal(JsonValueKind.Null, member.GetProperty("trainerId").ValueKind);
    }

    [Fact]
    public async Task A_trainer_cannot_hand_themselves_clients()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorNoReparte");
        var trainerId = await gym.CreateStaffAsync("trainer");
        var memberId = await gym.CreateMemberAsync("Socio Disputado");

        using var trainerClient = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");
        using var response = await trainerClient.PostAsJsonAsync(
            "/api/members/trainer", new { trainerId, memberIds = new[] { memberId } }, Json.Options);

        // Repartir la cartera de clientes es una decision de administracion (politica GymAdmin).
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Reception_cannot_assign_trainers()
    {
        using var gym = await _fixture.RegisterGymAsync("RecepcionNoReparte");
        var trainerId = await gym.CreateStaffAsync("trainer");
        var memberId = await gym.CreateMemberAsync("Socio Recepcion");

        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");
        using var response = await reception.PostAsJsonAsync(
            "/api/members/trainer", new { trainerId, memberIds = new[] { memberId } }, Json.Options);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- el periodo lo calcula el servidor ----------------------------------------------------

    [Theory]
    [InlineData("Dia", 0)]
    [InlineData("Semana", 6)]
    public async Task The_period_comes_from_the_scope_and_not_from_the_request(string scope, int daysAfter)
    {
        using var gym = await _fixture.RegisterGymAsync($"Periodo{scope}");
        var memberId = await gym.CreateMemberAsync($"Socio {scope}");
        var exerciseId = await gym.CreateExerciseAsync($"Sentadilla {scope}");
        var start = new DateOnly(2026, 8, 3);

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope,
            startDate = start,
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        // La fecha de fin no viaja en la peticion. Es lo que decide si el socio ve la rutina hoy, asi
        // que un navegador con la fecha mal puesta no puede dejar una rutina "de hoy" vigente un ano.
        Assert.Equal(start.ToString("yyyy-MM-dd"), routine.GetProperty("startDate").GetString());
        Assert.Equal(
            start.AddDays(daysAfter).ToString("yyyy-MM-dd"),
            routine.GetProperty("endDate").GetString());
    }

    [Theory]
    // Caso normal: del 3 de agosto al 2 de septiembre, un mes justo.
    [InlineData("2026-08-03", "2026-09-02")]
    // El caso que hizo falta arreglar: AddMonths recorta el 31 de febrero al 28, y restarle un dia
    // daria el 27, dejando al socio sin rutina justo el ultimo dia del mes.
    [InlineData("2027-01-31", "2027-02-28")]
    // Con 30 dias fijos este terminaria el 2 de marzo, que no es lo que nadie entiende por un mes.
    [InlineData("2027-01-15", "2027-02-14")]
    public async Task A_monthly_routine_covers_a_calendar_month_and_not_thirty_days(string start, string end)
    {
        using var gym = await _fixture.RegisterGymAsync($"PeriodoMes{start.Replace("-", "")}");
        var memberId = await gym.CreateMemberAsync("Socio Mensual");
        var exerciseId = await gym.CreateExerciseAsync($"Peso muerto {start}");

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Mes",
            startDate = DateOnly.Parse(start),
            exercises = new[] { new { exerciseId, sets = 4, reps = "8" } }
        });

        Assert.Equal(end, routine.GetProperty("endDate").GetString());
    }

    [Fact]
    public async Task The_day_is_dropped_for_a_single_day_routine()
    {
        using var gym = await _fixture.RegisterGymAsync("DiaSinReparto");
        var memberId = await gym.CreateMemberAsync("Socio Hoy");
        var exerciseId = await gym.CreateExerciseAsync("Flexiones de hoy");

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Dia",
            exercises = new[]
            {
                new { exerciseId, date = GymDay.Today.AddDays(3), sets = 3, reps = "12" }
            }
        });

        // Una rutina de un solo dia con los ejercicios repartidos entre varias fechas seria una rutina
        // que el socio no puede hacer. Se descarta en silencio porque el formulario puede arrastrarlo
        // de una seleccion anterior sin que nadie lo haya pedido.
        var line = routine.GetProperty("exercises").EnumerateArray().Single();
        Assert.Equal(JsonValueKind.Null, line.GetProperty("date").ValueKind);
    }

    // ---- los dias sueltos ---------------------------------------------------------------------

    [Fact]
    public async Task The_marked_days_are_saved_exactly_as_they_were_marked()
    {
        using var gym = await _fixture.RegisterGymAsync("DiasSueltos");
        var memberId = await gym.CreateMemberAsync("Socio A Dias");
        var exerciseId = await gym.CreateExerciseAsync("Sentadilla suelta");

        // El caso que pidio el gimnasio: el 2, el 5, el 10, el 20 y el 30, no "del 2 al 30".
        var days = new[]
        {
            new DateOnly(2026, 9, 2),
            new DateOnly(2026, 9, 5),
            new DateOnly(2026, 9, 10),
            new DateOnly(2026, 9, 20),
            new DateOnly(2026, 9, 30)
        };

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Mes",
            // Desordenados y con uno repetido: la pantalla no tiene por que mandarlos limpios.
            days = new[] { days[2], days[0], days[4], days[1], days[2], days[3] },
            exercises = new[] { new { exerciseId, date = days[3], sets = 3, reps = "10" } }
        });

        var saved = routine.GetProperty("days").EnumerateArray().Select(d => d.GetString()).ToList();
        Assert.Equal(days.Select(d => d.ToString("yyyy-MM-dd")), saved);

        // El inicio y el fin salen del primero y del ultimo, no de la peticion.
        Assert.Equal("2026-09-02", routine.GetProperty("startDate").GetString());
        Assert.Equal("2026-09-30", routine.GetProperty("endDate").GetString());
        Assert.Equal(
            days[3].ToString("yyyy-MM-dd"),
            routine.GetProperty("exercises").EnumerateArray().Single().GetProperty("date").GetString());
    }

    [Fact]
    public async Task A_day_between_two_marked_days_is_not_a_training_day()
    {
        using var gym = await _fixture.RegisterGymAsync("HuecoEntreDias");
        var memberId = await gym.CreateMemberAsync("Socio Con Hueco");
        var exerciseId = await gym.CreateExerciseAsync("Remo con hueco");
        var today = GymDay.Today;

        // Hoy cae dentro del periodo (ayer -> manana) pero **no** esta marcado. Con el modelo anterior,
        // que solo guardaba el primer y el ultimo dia, esta rutina se le habria aparecido hoy al socio.
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            days = new[] { today.AddDays(-1), today.AddDays(1) },
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        Assert.Equal(today.AddDays(-1).ToString("yyyy-MM-dd"), routine.GetProperty("startDate").GetString());
        Assert.Equal(today.AddDays(1).ToString("yyyy-MM-dd"), routine.GetProperty("endDate").GetString());
        Assert.False(routine.GetProperty("currentToday").GetBoolean());
    }

    [Fact]
    public async Task An_exercise_cannot_be_put_on_a_day_that_is_not_marked()
    {
        using var gym = await _fixture.RegisterGymAsync("DiaNoMarcado");
        var memberId = await gym.CreateMemberAsync("Socio Mal Repartido");
        var exerciseId = await gym.CreateExerciseAsync("Zancada perdida");

        using var response = await gym.TryPostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            days = new[] { new DateOnly(2026, 9, 2), new DateOnly(2026, 9, 5) },
            // El 3 no esta marcado: el socio no entrena ese dia, asi que ahi el ejercicio no lo veria
            // nadie. Se rechaza entero en vez de guardarlo donde no se ve.
            exercises = new[] { new { exerciseId, date = new DateOnly(2026, 9, 3), sets = 3, reps = "10" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_marked_days_are_refused()
    {
        using var gym = await _fixture.RegisterGymAsync("DemasiadosDias");
        var memberId = await gym.CreateMemberAsync("Socio Interminable");
        var exerciseId = await gym.CreateExerciseAsync("Ejercicio interminable");
        var start = new DateOnly(2026, 1, 1);

        using var response = await gym.TryPostAsync("/api/routines", new
        {
            memberId,
            scope = "Mes",
            days = Enumerable.Range(0, TrainingDayRules.MaxDays + 1).Select(start.AddDays).ToArray(),
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_request_without_days_still_covers_the_whole_period()
    {
        using var gym = await _fixture.RegisterGymAsync("SinDiasMarcados");
        var memberId = await gym.CreateMemberAsync("Socio Sin Marcar");
        var exerciseId = await gym.CreateExerciseAsync("Press sin marcar");
        var start = new DateOnly(2026, 8, 3);

        // La forma que tenia esta API antes de que se pudieran marcar dias: solo el alcance y la fecha
        // de inicio. Tiene que seguir significando lo mismo — los siete dias, uno a uno — o cualquier
        // rutina creada asi dejaria de verse en los dias intermedios.
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            startDate = start,
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        var saved = routine.GetProperty("days").EnumerateArray().Select(d => d.GetString()).ToList();
        Assert.Equal(7, saved.Count);
        Assert.Equal(Enumerable.Range(0, 7).Select(i => start.AddDays(i).ToString("yyyy-MM-dd")), saved);
        Assert.Equal("Semana", routine.GetProperty("scope").GetString());
    }

    [Fact]
    public async Task The_scope_describes_the_days_that_ended_up_marked()
    {
        using var gym = await _fixture.RegisterGymAsync("AlcanceDerivado");
        var memberId = await gym.CreateMemberAsync("Socio Recortado");
        var exerciseId = await gym.CreateExerciseAsync("Fondo recortado");

        // Se pulso "Un mes" y luego se dejaron dos dias seguidos. La etiqueta tiene que describir lo
        // que quedo marcado, no el boton que se pulso: el alcance sale de los dias, no de la peticion.
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Mes",
            days = new[] { new DateOnly(2026, 9, 2), new DateOnly(2026, 9, 3) },
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        Assert.Equal("Semana", routine.GetProperty("scope").GetString());
    }

    [Fact]
    public async Task An_exercise_keeps_the_day_it_was_put_on()
    {
        using var gym = await _fixture.RegisterGymAsync("RepartoPorFecha");
        var memberId = await gym.CreateMemberAsync("Socio Repartido");
        var primero = await gym.CreateExerciseAsync("Press del primer dia");
        var segundo = await gym.CreateExerciseAsync("Remo del segundo dia");
        var lunes = new DateOnly(2026, 9, 7);
        var jueves = new DateOnly(2026, 9, 10);

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            days = new[] { lunes, jueves },
            exercises = new[]
            {
                new { exerciseId = primero, date = lunes, sets = 4, reps = "8" },
                new { exerciseId = segundo, date = jueves, sets = 3, reps = "10" }
            }
        });

        var lines = routine.GetProperty("exercises").EnumerateArray().ToList();
        Assert.Equal(lunes.ToString("yyyy-MM-dd"), lines[0].GetProperty("date").GetString());
        Assert.Equal(jueves.ToString("yyyy-MM-dd"), lines[1].GetProperty("date").GetString());
        // El orden en pantalla es el orden de la sesion.
        Assert.Equal(0, lines[0].GetProperty("position").GetInt32());
        Assert.Equal(1, lines[1].GetProperty("position").GetInt32());
    }

    // ---- validacion ---------------------------------------------------------------------------

    [Fact]
    public async Task A_routine_needs_at_least_one_exercise()
    {
        using var gym = await _fixture.RegisterGymAsync("RutinaVacia");
        var memberId = await gym.CreateMemberAsync("Socio Sin Ejercicios");

        using var response = await gym.TryPostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = Array.Empty<object>()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_bad_line_stops_the_whole_routine_before_anything_is_written()
    {
        using var gym = await _fixture.RegisterGymAsync("LineaInvalida");
        var memberId = await gym.CreateMemberAsync("Socio Series");
        var good = await gym.CreateExerciseAsync("Curl valido");
        var bad = await gym.CreateExerciseAsync("Curl sin series");

        using var response = await gym.TryPostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = new[]
            {
                new { exerciseId = good, sets = 3, reps = "10" },
                new { exerciseId = bad, sets = 0, reps = "10" }
            }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // Una rutina a la que le falta el segundo ejercicio es peor que una rutina que no se creo.
        var routines = await gym.GetAsync($"/api/routines?memberId={memberId}");
        Assert.Empty(routines.EnumerateArray());
    }

    [Fact]
    public async Task An_exercise_from_another_gym_cannot_be_prescribed()
    {
        using var alfa = await _fixture.RegisterGymAsync("EjercicioAjenoAlfa");
        using var beta = await _fixture.RegisterGymAsync("EjercicioAjenoBeta");

        var memberId = await alfa.CreateMemberAsync("Socio Alfa Rutina");
        var betaExerciseId = await beta.CreateExerciseAsync("Ejercicio de Beta");

        using var response = await alfa.TryPostAsync("/api/routines", new
        {
            memberId,
            scope = "Dia",
            exercises = new[] { new { exerciseId = betaExerciseId, sets = 3, reps = "10" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_member_from_another_gym_cannot_get_a_routine()
    {
        using var alfa = await _fixture.RegisterGymAsync("RutinaAjenaAlfa");
        using var beta = await _fixture.RegisterGymAsync("RutinaAjenaBeta");

        var betaMemberId = await beta.CreateMemberAsync("Socio Beta Rutina");
        var alfaExerciseId = await alfa.CreateExerciseAsync("Ejercicio de Alfa");

        using var response = await alfa.TryPostAsync("/api/routines", new
        {
            memberId = betaMemberId,
            scope = "Dia",
            exercises = new[] { new { exerciseId = alfaExerciseId, sets = 3, reps = "10" } }
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_inactive_exercise_cannot_be_prescribed()
    {
        using var gym = await _fixture.RegisterGymAsync("EjercicioInactivo");
        var memberId = await gym.CreateMemberAsync("Socio Inactivo");
        var exerciseId = await gym.CreateExerciseAsync("Ejercicio retirado");

        using var deleted = await gym.TryDeleteAsync($"/api/exercises/{exerciseId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var response = await gym.TryPostAsync("/api/routines", new
        {
            memberId,
            scope = "Dia",
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        // Las rutinas que ya lo usaban lo siguen mostrando (9.2), pero no se puede prescribir de nuevo
        // algo que salio del buscador.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- aislamiento entre gimnasios ----------------------------------------------------------

    [Fact]
    public async Task One_gym_never_sees_another_gyms_routines()
    {
        using var alfa = await _fixture.RegisterGymAsync("AislaRutinaAlfa");
        using var beta = await _fixture.RegisterGymAsync("AislaRutinaBeta");

        var alfaMember = await alfa.CreateMemberAsync("Socio de Alfa");
        var alfaExercise = await alfa.CreateExerciseAsync("Ejercicio Alfa aislado");
        var created = await alfa.PostAsync("/api/routines", new
        {
            memberId = alfaMember,
            scope = "Semana",
            exercises = new[] { new { exerciseId = alfaExercise, sets = 3, reps = "10" } }
        });

        Assert.Empty((await beta.GetAsync("/api/routines")).EnumerateArray());

        // Y tampoco por id: el borrado de una rutina que no es suya no debe encontrar nada.
        using var delete = await beta.TryDeleteAsync($"/api/routines/{created.GetGuid("id")}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        Assert.Single((await alfa.GetAsync("/api/routines")).EnumerateArray());
    }

    // ---- quien puede que ----------------------------------------------------------------------

    [Fact]
    public async Task Reception_can_neither_read_nor_assign_routines()
    {
        using var gym = await _fixture.RegisterGymAsync("RecepcionSinRutinas");
        var memberId = await gym.CreateMemberAsync("Socio Recepcion Rutina");
        var exerciseId = await gym.CreateExerciseAsync("Ejercicio Recepcion");

        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");

        using var read = await reception.GetAsync("/api/routines");
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);

        using var write = await reception.PostAsJsonAsync("/api/routines", new
        {
            memberId,
            scope = "Dia",
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        }, Json.Options);

        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
    }

    [Fact]
    public async Task A_trainer_can_assign_a_routine_and_it_is_signed_with_their_account()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorFirma");
        var memberId = await gym.CreateMemberAsync("Socio del Entrenador");
        var exerciseId = await gym.CreateExerciseAsync("Ejercicio del Entrenador");

        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");
        using var me = await trainer.GetAsync("/api/auth/me");
        await me.ShouldBeSuccessAsync("reading the trainer's own user");
        var trainerId = (await me.ReadJsonAsync()).GetGuid("id");

        // Un entrenador solo prescribe a sus miembros asignados; sin esto la rutina se rechaza.
        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { memberId } });

        using var response = await trainer.PostAsJsonAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        }, Json.Options);

        await response.ShouldBeSuccessAsync("a trainer assigning a routine");
        var routine = await response.ReadJsonAsync();

        // Sin trainerId en la peticion, la rutina queda firmada por el entrenador del socio, que es
        // quien la creo.
        Assert.Equal(trainerId, routine.GetGuid("trainerId"));
        Assert.False(string.IsNullOrWhiteSpace(routine.GetProperty("trainerName").GetString()));
    }

    [Fact]
    public async Task The_routine_falls_back_to_the_trainer_the_member_already_has()
    {
        using var gym = await _fixture.RegisterGymAsync("HeredaEntrenador");
        var trainerId = await gym.CreateStaffAsync("trainer");
        var memberId = await gym.CreateMemberAsync("Socio Heredado");
        var exerciseId = await gym.CreateExerciseAsync("Ejercicio Heredado");

        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { memberId } });

        // El propietario asigna la rutina sin decir de quien es: la ficha del socio ya lo sabe.
        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        Assert.Equal(trainerId, routine.GetGuid("trainerId"));
    }

    [Fact]
    public async Task A_member_cannot_reach_the_staff_routines_endpoint()
    {
        using var gym = await _fixture.RegisterGymAsync("SocioSinStaffRutinas");

        using var member = await TrainingFixtures.MemberClientAsync(_fixture, gym);
        using var response = await member.GetAsync("/api/routines");

        // Ese endpoint lista las rutinas de todo el gimnasio. Lo suyo lo lee en /api/me/routines.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- lo que ve el socio -------------------------------------------------------------------

    [Fact]
    public async Task A_member_sees_only_their_own_current_routine()
    {
        using var gym = await _fixture.RegisterGymAsync("SocioVeSuRutina");
        var exerciseId = await gym.CreateExerciseAsync("Sentadilla del socio");

        using var memberClient = await TrainingFixtures.MemberClientAsync(_fixture, gym);
        var summary = await (await memberClient.GetAsync("/api/me/summary")).ReadJsonAsync();
        var memberId = summary.GetGuid("memberId");

        var otherId = await gym.CreateMemberAsync("Otro Socio");

        // Vigente para el socio que consulta.
        await gym.PostAsync("/api/routines", new
        {
            memberId,
            name = "Mi rutina de hoy",
            scope = "Dia",
            exercises = new[] { new { exerciseId, sets = 4, reps = "12" } }
        });

        // Vencida: el periodo ya paso, asi que no es lo que le toca hacer.
        await gym.PostAsync("/api/routines", new
        {
            memberId,
            name = "Rutina del mes pasado",
            scope = "Semana",
            startDate = GymDay.Today.AddDays(-60),
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        // De otro socio del mismo gimnasio: el filtro por tenant no la separa, el token si.
        await gym.PostAsync("/api/routines", new
        {
            memberId = otherId,
            name = "Rutina de otro",
            scope = "Dia",
            exercises = new[] { new { exerciseId, sets = 5, reps = "5" } }
        });

        using var response = await memberClient.GetAsync("/api/me/routines");
        await response.ShouldBeSuccessAsync("a member reading their own routines");
        var routines = await response.ReadJsonAsync();

        var visible = routines.EnumerateArray().ToList();
        Assert.Single(visible);
        Assert.Equal("Mi rutina de hoy", visible[0].GetProperty("name").GetString());
        Assert.True(visible[0].GetProperty("currentToday").GetBoolean());
    }

    [Fact]
    public async Task Staff_cannot_read_the_member_routines_endpoint()
    {
        using var gym = await _fixture.RegisterGymAsync("StaffSinMeRutinas");

        using var response = await gym.TryGetAsync("/api/me/routines");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- borrado logico -----------------------------------------------------------------------

    [Fact]
    public async Task Removing_a_routine_hides_it_but_keeps_the_row()
    {
        using var gym = await _fixture.RegisterGymAsync("RutinaBorradoLogico");
        var memberId = await gym.CreateMemberAsync("Socio Retirado");
        var exerciseId = await gym.CreateExerciseAsync("Ejercicio retirable");

        var routine = await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = new[] { new { exerciseId, sets = 3, reps = "10" } }
        });

        var routineId = routine.GetGuid("id");
        using var deleted = await gym.TryDeleteAsync($"/api/routines/{routineId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        Assert.Empty((await gym.GetAsync("/api/routines")).EnumerateArray());

        // La fila se queda: es el registro de que se le asigno y cuando.
        var withInactive = await gym.GetAsync("/api/routines?includeInactive=true");
        var kept = withInactive.EnumerateArray().Single(r => r.GetGuid("id") == routineId);
        Assert.False(kept.GetProperty("active").GetBoolean());
        Assert.False(kept.GetProperty("currentToday").GetBoolean());
    }

    // ---- el coste de la consulta --------------------------------------------------------------

    /// <summary>
    /// La misma trampa que documenta <see cref="SqlRecorder"/>: leer una rutina no debe traer los bytes
    /// de las imagenes de sus ejercicios. Medir el tamano de la respuesta no lo detectaria, porque el
    /// DTO nunca serializa los archivos — el coste esta en la base y en la memoria del servidor.
    /// </summary>
    [Fact]
    public async Task Reading_a_routine_never_reads_the_media_bytes()
    {
        using var gym = await _fixture.RegisterGymAsync("RutinaLigera");
        var memberId = await gym.CreateMemberAsync("Socio Ligero");
        var heavy = TrainingMedia.PngOfSize(1024 * 1024);
        var exerciseIds = new List<Guid>();

        foreach (var name in new[] { "Press pesado", "Remo pesado", "Sentadilla pesada" })
        {
            using var form = TrainingMedia.ExerciseForm(name, imageBytes: heavy);
            using var created = await gym.TryPostFormAsync("/api/exercises", form);
            await created.ShouldBeSuccessAsync($"creating '{name}'");
            exerciseIds.Add((await created.ReadJsonAsync()).GetGuid("id"));
        }

        await gym.PostAsync("/api/routines", new
        {
            memberId,
            scope = "Semana",
            exercises = exerciseIds.Select(id => new { exerciseId = id, sets = 3, reps = "10" }).ToArray()
        });

        IReadOnlyList<string> executed;
        using (_fixture.Factory.Sql.Record())
        {
            var listing = await gym.GetAsync("/api/routines");
            Assert.Single(listing.EnumerateArray());
            executed = _fixture.Factory.Sql.Commands;
        }

        Assert.NotEmpty(executed);

        var offenders = executed.Where(sql => sql.Contains("\"Bytes\"", StringComparison.Ordinal)).ToList();
        Assert.True(
            offenders.Count == 0,
            "Reading a routine read the media bytes out of the database. Only the exercise metadata and "
            + "the image hash should be selected — check that RoutineReadService.BaseQuery does not "
            + "Include the media. Offending SQL:\n" + string.Join("\n---\n", offenders));
    }
}
