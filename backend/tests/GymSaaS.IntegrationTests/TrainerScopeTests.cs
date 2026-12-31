using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Lo que un entrenador alcanza dentro de su propio gimnasio: sus miembros asignados, no todos.
/// <para>
/// Las pruebas de aislamiento entre gimnasios no lo cubren — el entrenador y los demas socios
/// comparten tenant—, asi que sin estas un cambio que quitara el filtro por <c>TrainerId</c>
/// devolveria a la pantalla "Mis miembros" todo el gimnasio sin que nada se pusiera en rojo.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class TrainerScopeTests
{
    private readonly ApiFixture _fixture;

    public TrainerScopeTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_trainer_lists_only_their_assigned_members_while_the_owner_lists_all()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorMisMiembros");
        using var context = await TrainerContext.CreateAsync(_fixture, gym);

        using var response = await context.Trainer.GetAsync("/api/members");
        await response.ShouldBeSuccessAsync("listing members as the trainer");
        var trainerSees = (await response.ReadJsonAsync()).MemberIds().ToList();

        // Ni el socio de otro entrenador ni el que no tiene entrenador.
        Assert.Equal(new[] { context.MineId }, trainerSees);

        var ownerSees = (await gym.GetAsync("/api/members")).MemberIds().ToList();
        Assert.Contains(context.MineId, ownerSees);
        Assert.Contains(context.OthersId, ownerSees);
        Assert.Contains(context.UnassignedId, ownerSees);
    }

    [Fact]
    public async Task A_trainer_books_a_class_seat_only_for_their_own_members()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorReservas");
        using var context = await TrainerContext.CreateAsync(_fixture, gym);
        var classId = await gym.CreateClassAsync("Spinning");

        foreach (var memberId in new[] { context.OthersId, context.UnassignedId })
        {
            using var refused = await context.Trainer.PostAsJsonAsync(
                "/api/classes/reservations", new { classId, memberId }, Json.Options);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }

        using var allowed = await context.Trainer.PostAsJsonAsync(
            "/api/classes/reservations", new { classId, memberId = context.MineId }, Json.Options);
        await allowed.ShouldBeSuccessAsync("booking the trainer's own member");

        var booked = ReservedMemberIds(await gym.GetAsync("/api/classes"), classId);
        Assert.Equal(new[] { context.MineId }, booked);
    }

    [Fact]
    public async Task A_trainer_cancels_only_the_bookings_of_their_own_members()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorCancela");
        using var context = await TrainerContext.CreateAsync(_fixture, gym);
        var classId = await gym.CreateClassAsync("Yoga");

        // Las reservas las hace recepcion (aqui, el propietario), como en el dia a dia.
        await gym.PostAsync("/api/classes/reservations", new { classId, memberId = context.MineId });
        await gym.PostAsync("/api/classes/reservations", new { classId, memberId = context.OthersId });
        var reservationOf = ReservationIds(await gym.GetAsync("/api/classes"), classId);

        using var refused = await context.Trainer.PostAsJsonAsync(
            $"/api/classes/reservations/{reservationOf[context.OthersId]}/cancel", new { }, Json.Options);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        using var allowed = await context.Trainer.PostAsJsonAsync(
            $"/api/classes/reservations/{reservationOf[context.MineId]}/cancel", new { }, Json.Options);
        await allowed.ShouldBeSuccessAsync("cancelling the booking of the trainer's own member");

        // La reserva ajena sigue en pie; solo cayo la propia.
        var booked = ReservedMemberIds(await gym.GetAsync("/api/classes"), classId);
        Assert.Equal(new[] { context.OthersId }, booked);
    }

    [Fact]
    public async Task The_owner_still_books_any_member()
    {
        using var gym = await _fixture.RegisterGymAsync("EntrenadorPropietario");
        using var context = await TrainerContext.CreateAsync(_fixture, gym);
        var classId = await gym.CreateClassAsync("Funcional");

        await gym.PostAsync("/api/classes/reservations", new { classId, memberId = context.OthersId });
        await gym.PostAsync("/api/classes/reservations", new { classId, memberId = context.UnassignedId });

        var booked = ReservedMemberIds(await gym.GetAsync("/api/classes"), classId);
        Assert.Equal(2, booked.Count);
    }

    // ---- helpers -----------------------------------------------------------------------------

    private static Dictionary<Guid, Guid> ReservationIds(JsonElement classes, Guid classId) =>
        classes.EnumerateArray()
            .Single(c => c.GetGuid("id") == classId)
            .GetProperty("reservations")
            .EnumerateArray()
            .ToDictionary(r => r.GetGuid("memberId"), r => r.GetGuid("id"));

    private static List<Guid> ReservedMemberIds(JsonElement classes, Guid classId) =>
        classes.EnumerateArray()
            .Single(c => c.GetGuid("id") == classId)
            .GetProperty("reservations")
            .EnumerateArray()
            .Where(r => r.GetProperty("status").GetString() == "confirmed")
            .Select(r => r.GetGuid("memberId"))
            .ToList();

    /// <summary>
    /// Un entrenador con sesion propia y tres socios: uno suyo, uno de otro entrenador y uno sin
    /// entrenador.
    /// </summary>
    private sealed class TrainerContext : IDisposable
    {
        private TrainerContext(HttpClient trainer, Guid mineId, Guid othersId, Guid unassignedId)
        {
            Trainer = trainer;
            MineId = mineId;
            OthersId = othersId;
            UnassignedId = unassignedId;
        }

        public HttpClient Trainer { get; }

        public Guid MineId { get; }

        public Guid OthersId { get; }

        public Guid UnassignedId { get; }

        public static async Task<TrainerContext> CreateAsync(ApiFixture fixture, GymSession gym)
        {
            var mineId = await gym.CreateMemberAsync("Socio Mio");
            var othersId = await gym.CreateMemberAsync("Socio Ajeno");
            var unassignedId = await gym.CreateMemberAsync("Socio Sin Entrenador");

            var trainer = await TrainingFixtures.StaffClientAsync(fixture, gym, "trainer");
            using var me = await trainer.GetAsync("/api/auth/me");
            await me.ShouldBeSuccessAsync("reading the trainer's own user");
            var trainerId = (await me.ReadJsonAsync()).GetGuid("id");

            var otherTrainerId = await gym.CreateStaffAsync("trainer");

            await gym.PostAsync("/api/members/trainer", new { trainerId, memberIds = new[] { mineId } });
            await gym.PostAsync("/api/members/trainer", new { trainerId = otherTrainerId, memberIds = new[] { othersId } });

            return new TrainerContext(trainer, mineId, othersId, unassignedId);
        }

        public void Dispose() => Trainer.Dispose();
    }
}
