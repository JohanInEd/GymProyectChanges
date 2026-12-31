using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// La evaluacion del socio (su dia, su salud, como come) y su registro de comidas. Son datos sensibles:
/// nada se guarda ni se muestra sin el consentimiento que el socio da desde su app, y retirarlo los oculta
/// al personal.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AssessmentTests
{
    private readonly ApiFixture _fixture;

    public AssessmentTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Nothing_is_saved_before_the_member_consents()
    {
        using var gym = await _fixture.RegisterGymAsync("SinConsentimiento");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "SinConsentimiento", sets: 1);

        using var own = await context.Member.PostAsJsonAsync("/api/me/assessment", Sample(), Json.Options);
        Assert.Equal(HttpStatusCode.Conflict, own.StatusCode);

        using var meal = await context.Member.PutAsJsonAsync("/api/me/meals/Lunch", new { status = "Done" }, Json.Options);
        Assert.Equal(HttpStatusCode.Conflict, meal.StatusCode);

        using var byTrainer = await gym.TryPostAsync($"/api/members/{context.MemberId}/assessments", Sample());
        Assert.Equal(HttpStatusCode.Conflict, byTrainer.StatusCode);
    }

    [Fact]
    public async Task After_consent_the_member_fills_it_in_and_the_staff_sees_it()
    {
        using var gym = await _fixture.RegisterGymAsync("ConConsentimiento");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "ConConsentimiento", sets: 1);

        using (var consent = await context.Member.PutAsync("/api/me/consent", null))
        {
            await consent.ShouldBeSuccessAsync("giving consent");
        }

        using (var saved = await context.Member.PostAsJsonAsync("/api/me/assessment", Sample(), Json.Options))
        {
            await saved.ShouldBeSuccessAsync("saving own assessment");
            var own = await saved.ReadJsonAsync();
            Assert.Equal("Member", own.GetProperty("latest").GetProperty("source").GetString());
        }

        var view = await gym.GetAsync($"/api/members/{context.MemberId}/assessments");
        Assert.NotEqual(JsonValueKind.Null, view.GetProperty("consentAt").ValueKind);
        var latest = Assert.Single(view.GetProperty("assessments").EnumerateArray());
        Assert.Equal("Rodilla derecha operada", latest.GetProperty("injuries").GetString());
        Assert.Equal("Sedentario", latest.GetProperty("activityLevel").GetString());
        Assert.Equal("PerderGrasa", latest.GetProperty("goal").GetString());
    }

    [Fact]
    public async Task The_trainer_can_add_an_evaluation_and_they_stack_newest_first()
    {
        using var gym = await _fixture.RegisterGymAsync("Reevaluacion");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Reevaluacion", sets: 1);
        using (var consent = await context.Member.PutAsync("/api/me/consent", null)) { await consent.ShouldBeSuccessAsync("consent"); }
        using (var first = await context.Member.PostAsJsonAsync("/api/me/assessment", Sample(), Json.Options)) { await first.ShouldBeSuccessAsync("first"); }

        var view = await gym.PostAsync($"/api/members/{context.MemberId}/assessments", Sample() with { Goal = "Fuerza" });

        var assessments = view.GetProperty("assessments").EnumerateArray().ToList();
        Assert.Equal(2, assessments.Count);
        Assert.Equal("Trainer", assessments[0].GetProperty("source").GetString());
        Assert.Equal("Fuerza", assessments[0].GetProperty("goal").GetString());
    }

    [Fact]
    public async Task Revoking_consent_hides_everything_from_the_staff()
    {
        using var gym = await _fixture.RegisterGymAsync("Retira");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Retira", sets: 1);
        using (var consent = await context.Member.PutAsync("/api/me/consent", null)) { await consent.ShouldBeSuccessAsync("consent"); }
        using (var saved = await context.Member.PostAsJsonAsync("/api/me/assessment", Sample(), Json.Options)) { await saved.ShouldBeSuccessAsync("save"); }
        using (var meal = await context.Member.PutAsJsonAsync("/api/me/meals/Breakfast", new { status = "Done" }, Json.Options)) { await meal.ShouldBeSuccessAsync("meal"); }

        using (var revoke = await context.Member.DeleteAsync("/api/me/consent")) { await revoke.ShouldBeSuccessAsync("revoke"); }

        var view = await gym.GetAsync($"/api/members/{context.MemberId}/assessments");
        Assert.Equal(JsonValueKind.Null, view.GetProperty("consentAt").ValueKind);
        Assert.Empty(view.GetProperty("assessments").EnumerateArray());
        Assert.Empty((await gym.GetAsync($"/api/members/{context.MemberId}/meals")).GetProperty("logs").EnumerateArray());
    }

    [Fact]
    public async Task Marking_a_meal_twice_corrects_it_and_the_trainer_sees_it()
    {
        using var gym = await _fixture.RegisterGymAsync("Comidas");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Comidas", sets: 1);
        using (var consent = await context.Member.PutAsync("/api/me/consent", null)) { await consent.ShouldBeSuccessAsync("consent"); }

        using (var first = await context.Member.PutAsJsonAsync("/api/me/meals/Lunch", new { status = "Skipped" }, Json.Options)) { await first.ShouldBeSuccessAsync("first"); }
        using (var second = await context.Member.PutAsJsonAsync("/api/me/meals/lunch", new { status = "Partial", note = "Solo la mitad del arroz" }, Json.Options)) { await second.ShouldBeSuccessAsync("second"); }

        var log = Assert.Single((await gym.GetAsync($"/api/members/{context.MemberId}/meals")).GetProperty("logs").EnumerateArray());
        Assert.Equal("Lunch", log.GetProperty("meal").GetString());
        Assert.Equal("Partial", log.GetProperty("status").GetString());
        Assert.Equal("Solo la mitad del arroz", log.GetProperty("note").GetString());
        Assert.Equal(GymDay.Today, DateOnly.Parse(log.GetProperty("date").GetString()!));
    }

    [Fact]
    public async Task Invalid_options_are_rejected()
    {
        using var gym = await _fixture.RegisterGymAsync("Opciones");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "Opciones", sets: 1);
        using (var consent = await context.Member.PutAsync("/api/me/consent", null)) { await consent.ShouldBeSuccessAsync("consent"); }

        using var badGoal = await context.Member.PostAsJsonAsync("/api/me/assessment", Sample() with { Goal = "Volar" }, Json.Options);
        Assert.Equal(HttpStatusCode.BadRequest, badGoal.StatusCode);

        using var badSleep = await context.Member.PostAsJsonAsync("/api/me/assessment", Sample() with { SleepHours = 30m }, Json.Options);
        Assert.Equal(HttpStatusCode.BadRequest, badSleep.StatusCode);

        using var badMeal = await context.Member.PutAsJsonAsync("/api/me/meals/Merienda", new { status = "Done" }, Json.Options);
        Assert.Equal(HttpStatusCode.BadRequest, badMeal.StatusCode);
    }

    [Fact]
    public async Task Reception_cannot_see_it_and_a_trainer_only_sees_their_own_members()
    {
        using var gym = await _fixture.RegisterGymAsync("SaludPermisos");
        using var context = await WorkoutContext.CreateAsync(_fixture, gym, "SaludPermisos", sets: 1);
        using (var consent = await context.Member.PutAsync("/api/me/consent", null)) { await consent.ShouldBeSuccessAsync("consent"); }

        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");
        using (var asReception = await reception.GetAsync($"/api/members/{context.MemberId}/assessments"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, asReception.StatusCode);
        }

        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");
        using (var notAssigned = await trainer.GetAsync($"/api/members/{context.MemberId}/assessments"))
        {
            Assert.Equal(HttpStatusCode.NotFound, notAssigned.StatusCode);
        }

        var trainerId = (await gym.GetAsync("/api/staff")).EnumerateArray()
            .Single(s => s.GetProperty("role").GetString() == "trainer").GetGuid("id");
        await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { context.MemberId } });

        using var assigned = await trainer.GetAsync($"/api/members/{context.MemberId}/assessments");
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
    }

    [Fact]
    public async Task One_gym_cannot_read_another_gyms_member_assessment()
    {
        using var alfa = await _fixture.RegisterGymAsync("SaludAlfa");
        using var beta = await _fixture.RegisterGymAsync("SaludBeta");
        using var context = await WorkoutContext.CreateAsync(_fixture, alfa, "SaludAlfa", sets: 1);
        using (var consent = await context.Member.PutAsync("/api/me/consent", null)) { await consent.ShouldBeSuccessAsync("consent"); }

        using var response = await beta.TryGetAsync($"/api/members/{context.MemberId}/assessments");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static AssessmentBody Sample() => new()
    {
        Occupation = "Oficinista",
        ActivityLevel = "sedentario",
        SleepHours = 6.5m,
        DaysPerWeek = 3,
        PreferredSchedule = "Noche",
        SessionMinutes = 60,
        TrainingExperience = "Ninguna",
        Injuries = "Rodilla derecha operada",
        MedicalConditions = "Hipertension controlada",
        Medications = "Losartan",
        MedicalClearance = true,
        Goal = "PerderGrasa",
        MealsPerDay = 3,
        Allergies = "Mani",
        WaterLiters = 1.5m
    };

    private sealed record AssessmentBody
    {
        public string? Occupation { get; init; }
        public string? ActivityLevel { get; init; }
        public decimal? SleepHours { get; init; }
        public int? DaysPerWeek { get; init; }
        public string? PreferredSchedule { get; init; }
        public int? SessionMinutes { get; init; }
        public string? TrainingExperience { get; init; }
        public string? Injuries { get; init; }
        public string? MedicalConditions { get; init; }
        public string? Medications { get; init; }
        public bool? MedicalClearance { get; init; }
        public string? Goal { get; init; }
        public int? MealsPerDay { get; init; }
        public string? Allergies { get; init; }
        public decimal? WaterLiters { get; init; }
    }
}
