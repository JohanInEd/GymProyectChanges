using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GymSaaS.Domain.Common;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Los planes de alimentacion (especificacion 4.5). Cubre lo que no se ve leyendo el codigo: que se
/// asignan al mismo calendario de dias sueltos que las rutinas, que el socio solo ve el suyo y solo
/// los dias marcados, y que un plan con las tres comidas vacias no se guarda.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class MealPlanTests
{
    private readonly ApiFixture _fixture;

    public MealPlanTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_meal_plan_is_saved_with_the_days_that_were_marked()
    {
        using var gym = await _fixture.RegisterGymAsync("DietaDias");
        var memberId = await gym.CreateMemberAsync("Socio Dieta");
        var days = new[] { new DateOnly(2026, 9, 2), new DateOnly(2026, 9, 5), new DateOnly(2026, 9, 10) };

        var plan = await gym.PostAsync("/api/meal-plans", new
        {
            memberId,
            // Desordenados y con uno repetido: la pantalla no tiene por que mandarlos limpios.
            days = new[] { days[2], days[0], days[1], days[0] },
            breakfast = "3 huevos y avena",
            lunch = "150 g de pollo con arroz",
            dinner = "Pescado al horno"
        });

        var saved = plan.GetProperty("days").EnumerateArray().Select(d => d.GetString()).ToList();
        Assert.Equal(days.Select(d => d.ToString("yyyy-MM-dd")), saved);

        // Las fechas no viajan en la peticion: salen del primer y del ultimo dia marcado.
        Assert.Equal("2026-09-02", plan.GetProperty("startDate").GetString());
        Assert.Equal("2026-09-10", plan.GetProperty("endDate").GetString());
        Assert.Equal("3 huevos y avena", plan.GetProperty("breakfast").GetString());
        Assert.Equal("Plan de alimentacion", plan.GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_day_between_two_marked_days_is_not_a_diet_day()
    {
        using var gym = await _fixture.RegisterGymAsync("DietaConHueco");
        var memberId = await gym.CreateMemberAsync("Socio Con Hueco");
        var today = GymDay.Today;

        // Hoy cae dentro del periodo (ayer -> manana) pero no esta marcado: la dieta del lunes y el
        // miercoles no rige el martes.
        var plan = await gym.PostAsync("/api/meal-plans", new
        {
            memberId,
            days = new[] { today.AddDays(-1), today.AddDays(1) },
            lunch = "Ensalada"
        });

        Assert.False(plan.GetProperty("currentToday").GetBoolean());
    }

    [Fact]
    public async Task A_meal_plan_with_the_three_meals_empty_is_refused()
    {
        using var gym = await _fixture.RegisterGymAsync("DietaVacia");
        var memberId = await gym.CreateMemberAsync("Socio Sin Comidas");

        using var response = await gym.TryPostAsync("/api/meal-plans", new
        {
            memberId,
            days = new[] { GymDay.Today },
            // Solo espacios: despues de limpiarlas las tres quedan vacias, y una tarjeta en blanco en
            // el telefono del socio parece un plan que nadie escribio.
            breakfast = "   ",
            lunch = (string?)null,
            dinner = ""
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_meal_plan_needs_at_least_one_marked_day()
    {
        using var gym = await _fixture.RegisterGymAsync("DietaSinDias");
        var memberId = await gym.CreateMemberAsync("Socio Sin Dias");

        using var response = await gym.TryPostAsync("/api/meal-plans", new
        {
            memberId,
            days = Array.Empty<DateOnly>(),
            breakfast = "Avena"
        });

        // A diferencia de la rutina, aqui no hay alcance del que deducir los dias: se marcan o no hay
        // plan. Rellenarlos con "hoy" seria inventarle al socio una dieta que nadie le puso.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_marked_days_are_refused()
    {
        using var gym = await _fixture.RegisterGymAsync("DietaInterminable");
        var memberId = await gym.CreateMemberAsync("Socio Interminable");
        var start = new DateOnly(2026, 1, 1);

        using var response = await gym.TryPostAsync("/api/meal-plans", new
        {
            memberId,
            days = Enumerable.Range(0, TrainingDayRules.MaxDays + 1).Select(start.AddDays).ToArray(),
            breakfast = "Avena"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_member_sees_only_their_own_meal_plan_for_today()
    {
        using var gym = await _fixture.RegisterGymAsync("SocioVeSuDieta");

        using var memberClient = await TrainingFixtures.MemberClientAsync(_fixture, gym);
        var summary = await (await memberClient.GetAsync("/api/me/summary")).ReadJsonAsync();
        var memberId = summary.GetGuid("memberId");
        var otherId = await gym.CreateMemberAsync("Otro Socio");
        var today = GymDay.Today;

        await gym.PostAsync("/api/meal-plans", new
        {
            memberId,
            name = "Mi dieta de hoy",
            days = new[] { today },
            breakfast = "Huevos"
        });

        // Del mes pasado: ya paso, asi que no es lo que le toca comer hoy.
        await gym.PostAsync("/api/meal-plans", new
        {
            memberId,
            name = "Dieta del mes pasado",
            days = new[] { today.AddDays(-40) },
            dinner = "Sopa"
        });

        // De otro socio del mismo gimnasio: el filtro por tenant no la separa, el token si.
        await gym.PostAsync("/api/meal-plans", new
        {
            memberId = otherId,
            name = "Dieta de otro",
            days = new[] { today },
            lunch = "Pasta"
        });

        using var response = await memberClient.GetAsync("/api/me/meal-plans");
        await response.ShouldBeSuccessAsync("a member reading their own meal plans");
        var plans = (await response.ReadJsonAsync()).EnumerateArray().ToList();

        Assert.Single(plans);
        Assert.Equal("Mi dieta de hoy", plans[0].GetProperty("name").GetString());
        Assert.True(plans[0].GetProperty("currentToday").GetBoolean());
    }

    [Fact]
    public async Task A_member_cannot_reach_the_staff_meal_plan_endpoint()
    {
        using var gym = await _fixture.RegisterGymAsync("SocioSinStaffDietas");

        using var member = await TrainingFixtures.MemberClientAsync(_fixture, gym);
        using var response = await member.GetAsync("/api/meal-plans");

        // Ese endpoint lista las dietas de todo el gimnasio. Lo suyo lo lee en /api/me/meal-plans.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Reception_cannot_assign_a_meal_plan()
    {
        using var gym = await _fixture.RegisterGymAsync("RecepcionSinDietas");
        var memberId = await gym.CreateMemberAsync("Socio De Recepcion");

        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");
        using var response = await reception.PostAsJsonAsync("/api/meal-plans", new
        {
            memberId,
            days = new[] { GymDay.Today },
            breakfast = "Avena"
        }, Json.Options);

        // Misma politica que las rutinas (TrainingAuthor): quien prescribe el entrenamiento prescribe
        // la dieta, y recepcion no hace ninguna de las dos.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Removing_a_meal_plan_hides_it_but_keeps_the_row()
    {
        using var gym = await _fixture.RegisterGymAsync("DietaBorradoLogico");
        var memberId = await gym.CreateMemberAsync("Socio Retirado");

        var plan = await gym.PostAsync("/api/meal-plans", new
        {
            memberId,
            days = new[] { GymDay.Today },
            dinner = "Pollo"
        });

        var planId = plan.GetGuid("id");
        using var deleted = await gym.TryDeleteAsync($"/api/meal-plans/{planId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var visible = await gym.GetAsync("/api/meal-plans");
        Assert.Empty(visible.EnumerateArray());

        // La fila sigue: es el registro de que se le asigno y cuando.
        var all = await gym.GetAsync("/api/meal-plans?includeInactive=true");
        var kept = all.EnumerateArray().Single();
        Assert.Equal(planId, kept.GetGuid("id"));
        Assert.False(kept.GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task A_gym_never_sees_the_meal_plans_of_another()
    {
        using var alfa = await _fixture.RegisterGymAsync("DietaAlfa");
        using var beta = await _fixture.RegisterGymAsync("DietaBeta");

        var memberId = await alfa.CreateMemberAsync("Socio De Alfa");
        var plan = await alfa.PostAsync("/api/meal-plans", new
        {
            memberId,
            days = new[] { GymDay.Today },
            breakfast = "Avena de Alfa"
        });

        Assert.Empty((await beta.GetAsync("/api/meal-plans")).EnumerateArray());

        // Y con el id exacto en la mano tampoco: el filtro por tenant hace que esa fila no exista aqui.
        using var response = await beta.TryDeleteAsync($"/api/meal-plans/{plan.GetGuid("id")}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
