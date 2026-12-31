using System.Globalization;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Registering a payment also renews an expired membership. It used to renew from "today" while
/// happily storing whatever PaidAt it was given, so a receptionist catching up on last week's
/// paperwork silently handed out a week of extra membership — money the gym never charged for.
/// These pin the rule that replaced it: the new period is anchored on the day the money came in,
/// and it never starts before the day the old period ended.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PaymentRenewalDateTests
{
    private const int PlanDays = 30;

    private readonly ApiFixture _fixture;

    public PaymentRenewalDateTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_backdated_payment_renews_from_the_payment_date_not_from_today()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var memberId = await ExpiredMemberAsync(gym, endedOn: Today.AddDays(-21));

        // The member paid a fortnight ago; reception is only entering it now.
        var paidOn = Today.AddDays(-14);
        await RegisterPaymentAsync(gym, memberId, paidOn);

        // Renewing from today would have run to today+30: fourteen days of membership nobody paid for.
        Assert.Equal(paidOn.AddDays(PlanDays), await EndDateAsync(gym, memberId));
    }

    [Fact]
    public async Task A_payment_entered_the_same_day_still_renews_from_today()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var memberId = await ExpiredMemberAsync(gym, endedOn: Today.AddDays(-3));

        await RegisterPaymentAsync(gym, memberId, Today);

        // The ordinary case — payment entered the day it is received — must be untouched by the fix.
        Assert.Equal(Today.AddDays(PlanDays), await EndDateAsync(gym, memberId));
    }

    [Fact]
    public async Task A_payment_older_than_the_expiry_stacks_on_the_old_end_date()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var endedOn = Today.AddDays(-10);
        var memberId = await ExpiredMemberAsync(gym, endedOn);

        // Paid while the membership was still running, registered only after it lapsed.
        await RegisterPaymentAsync(gym, memberId, paidOn: Today.AddDays(-20));

        // Anchoring on the payment date alone would end the new period at today-20+30 = today+10,
        // swallowing the ten days the member had already paid for. It stacks instead.
        Assert.Equal(endedOn.AddDays(PlanDays), await EndDateAsync(gym, memberId));
    }

    [Fact]
    public async Task A_member_who_renews_before_expiring_gets_the_days_added_on()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var endsOn = Today.AddDays(3);
        var memberId = await ActiveMemberAsync(gym, endsOn);

        // Paying a few days early is what every gym asks its members to do.
        await RegisterPaymentAsync(gym, memberId, Today);

        // The renewal used to be gated on the membership being expired or suspended, so an active
        // one fell straight through it: the payment was recorded, the money counted, and the dates
        // never moved. The member was charged for a month and turned away at the door three days
        // later. The days must stack on the end date they already had.
        Assert.Equal(endsOn.AddDays(PlanDays), await EndDateAsync(gym, memberId));
    }

    [Fact]
    public async Task A_payment_on_the_last_day_of_the_membership_still_extends_it()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var memberId = await ActiveMemberAsync(gym, endsOn: Today);

        await RegisterPaymentAsync(gym, memberId, Today);

        // The boundary the old comparison missed: it asked whether EndDate was strictly before
        // today, so paying on the last valid day bought nothing at all.
        Assert.Equal(Today.AddDays(PlanDays), await EndDateAsync(gym, memberId));
    }

    [Fact]
    public async Task Renewing_early_never_pushes_the_start_date_into_the_future()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var memberId = await ActiveMemberAsync(gym, endsOn: Today.AddDays(3));

        await RegisterPaymentAsync(gym, memberId, Today);

        // The obvious fix for the bug above — anchor both dates on the renewal — is wrong, and
        // quietly worse than what it replaces. The anchor here is the old end date, three days out,
        // and IsCurrentlyActive requires StartDate <= today: the member would pay to renew and be
        // refused at the door for the three days they had already paid for. A period that is still
        // running keeps its start; only a lapsed one opens a new one.
        Assert.True(await DateAsync(gym, memberId, "startDate") <= Today);
    }

    [Fact]
    public async Task Renewing_a_lapsed_membership_moves_the_start_date_but_not_the_join_date()
    {
        using var gym = await _fixture.RegisterGymAsync("Fechas");
        var memberId = await ExpiredMemberAsync(gym, endedOn: Today.AddDays(-40));
        var joinedBefore = await JoinedAtAsync(gym, memberId);

        await RegisterPaymentAsync(gym, memberId, Today);

        // A lapsed renewal opens a new period, so StartDate jumps to the payment day. The Analisis
        // chart used to count "altas" by StartDate and so showed every returning member as a new one,
        // in the month they came back instead of the month they joined. JoinedAt is what it counts by
        // now, and it must not move.
        Assert.Equal(Today, await DateAsync(gym, memberId, "startDate"));
        Assert.Equal(joinedBefore, await JoinedAtAsync(gym, memberId));
    }

    private static DateOnly Today => GymDay.Today;

    private static async Task<DateTimeOffset> JoinedAtAsync(GymSession gym, Guid memberId)
    {
        var members = await gym.GetAsync("/api/members");
        var member = members.EnumerateArray().Single(item => item.GetGuid("memberId") == memberId);

        return member.GetProperty("joinedAt").GetDateTimeOffset();
    }

    /// <summary>A member whose membership is still running and ends on the given day.</summary>
    private static async Task<Guid> ActiveMemberAsync(GymSession gym, DateOnly endsOn)
    {
        await gym.CreatePlanAsync("Mensual", price: 80_000m, durationDays: PlanDays);
        var memberId = await gym.CreateMemberAsync("Puntual Pagador", "Mensual", 80_000m);

        await gym.PutAsync($"/api/members/{memberId}/membership", new
        {
            startDate = endsOn.AddDays(-PlanDays),
            endDate = endsOn,
            planName = "Mensual"
        });

        return memberId;
    }

    /// <summary>A member whose membership ran out on the given day.</summary>
    private static async Task<Guid> ExpiredMemberAsync(GymSession gym, DateOnly endedOn)
    {
        await gym.CreatePlanAsync("Mensual", price: 80_000m, durationDays: PlanDays);
        var memberId = await gym.CreateMemberAsync("Cira Atrasada", "Mensual", 80_000m);

        await gym.PutAsync($"/api/members/{memberId}/membership", new
        {
            startDate = endedOn.AddDays(-PlanDays),
            endDate = endedOn,
            planName = "Mensual"
        });

        return memberId;
    }

    private static Task RegisterPaymentAsync(GymSession gym, Guid memberId, DateOnly paidOn) =>
        gym.PostAsync("/api/finance/payments", new
        {
            memberId,
            amount = 80_000m,
            paymentMethod = "Efectivo",
            paidAt = paidOn
        });

    private static Task<DateOnly> EndDateAsync(GymSession gym, Guid memberId) =>
        DateAsync(gym, memberId, "endDate");

    private static async Task<DateOnly> DateAsync(GymSession gym, Guid memberId, string property)
    {
        var members = await gym.GetAsync("/api/members");
        var member = members.EnumerateArray().Single(item => item.GetGuid("memberId") == memberId);

        return DateOnly.ParseExact(
            member.GetProperty(property).GetString()!,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
    }
}
