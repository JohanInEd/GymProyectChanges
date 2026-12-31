using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Los meses de Finanzas y del panel son los del calendario del gimnasio (Colombia), no los de UTC.
/// <para>
/// Con los de UTC, el mes empezaba a las 19:00 del ultimo dia: un pago de las 20:00 de ese dia contaba
/// como ingreso del mes siguiente. Y una fecha elegida por recepcion se guardaba a la medianoche UTC,
/// que en Colombia es el dia anterior, asi que la pantalla mostraba el pago con la fecha de ayer.
/// </para>
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class FinanceMonthBoundaryTests
{
    private readonly ApiFixture _fixture;

    public FinanceMonthBoundaryTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_chosen_payment_date_is_stored_at_the_gyms_midnight()
    {
        using var gym = await _fixture.RegisterGymAsync("FechaElegida");
        var memberId = await gym.CreateMemberAsync("Carla Fecha");
        var chosen = GymDay.Today.AddDays(-3);

        await gym.PostAsync("/api/finance/payments", new
        {
            memberId,
            amount = 50_000m,
            paymentMethod = "Efectivo",
            paidAt = chosen
        });

        await using var db = _fixture.Database.CreateInspectionContext();
        var paidAt = await db.Payments.IgnoreQueryFilters()
            .Where(p => p.MemberId == memberId && p.Amount == 50_000m)
            .Select(p => p.PaidAt)
            .SingleAsync();

        // La fecha que eligio recepcion es la que queda en el calendario del gimnasio, no la de ayer.
        Assert.Equal(GymDay.StartOf(chosen), paidAt);
        Assert.Equal(chosen, GymDay.DateOf(paidAt!.Value));
    }

    [Fact]
    public async Task A_payment_late_on_the_last_day_counts_in_that_month()
    {
        using var gym = await _fixture.RegisterGymAsync("CorteMes");
        var memberId = await gym.CreateMemberAsync("Dario Corte");
        await gym.RegisterPaymentAsync(memberId, 10_000m);
        await gym.RegisterPaymentAsync(memberId, 20_000m);

        var thisMonth = new DateOnly(GymDay.Today.Year, GymDay.Today.Month, 1);
        var monthStart = GymDay.StartOf(thisMonth);

        await using (var db = _fixture.Database.CreateInspectionContext())
        {
            // 20:00 del ultimo dia del mes anterior en Colombia, que en UTC ya es el dia 1 de este mes.
            await db.Payments.IgnoreQueryFilters()
                .Where(p => p.MemberId == memberId && p.Amount == 10_000m)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.PaidAt, monthStart.AddHours(-4)));
            // La 01:00 del dia 1 en Colombia: ya es este mes en los dos calendarios.
            await db.Payments.IgnoreQueryFilters()
                .Where(p => p.MemberId == memberId && p.Amount == 20_000m)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.PaidAt, monthStart.AddHours(1)));
        }

        var finance = await gym.GetAsync("/api/finance/summary");
        Assert.Equal(20_000m, finance.GetProperty("currentMonthRevenue").GetDecimal());
        Assert.Equal(10_000m, finance.GetProperty("previousMonthRevenue").GetDecimal());

        var previous = thisMonth.AddMonths(-1);
        var history = finance.GetProperty("monthlyHistory").EnumerateArray()
            .Single(m => m.GetProperty("year").GetInt32() == previous.Year && m.GetProperty("month").GetInt32() == previous.Month);
        Assert.Equal(10_000m, history.GetProperty("revenue").GetDecimal());

        // El panel general cuenta el mismo mes que Finanzas.
        var dashboard = await gym.GetAsync("/api/dashboard/summary");
        var summary = dashboard.GetProperty("financialSummary");
        Assert.Equal(20_000m, summary.GetProperty("currentMonthRevenue").GetDecimal());
        Assert.Equal(10_000m, summary.GetProperty("previousMonthRevenue").GetDecimal());
    }
}
