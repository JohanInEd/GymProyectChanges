using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Las correcciones de la revision del 1 de noviembre de 2026: renovar sin perder dias, dinero que se
/// puede corregir, cobros que no se duplican, roles que el servidor de verdad respeta y sesiones que se
/// cierran cuando se desactiva una cuenta.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class MoneyAndAccessFixTests
{
    private readonly ApiFixture _fixture;

    public MoneyAndAccessFixTests(ApiFixture fixture) => _fixture = fixture;

    private static DateOnly Today => GymDay.Today;

    // ---- renovacion ---------------------------------------------------------------------------

    [Fact]
    public async Task Renewing_early_onto_a_different_plan_stacks_the_new_plans_days_on_the_old_end_date()
    {
        using var gym = await _fixture.RegisterGymAsync("Renueva");
        await gym.CreatePlanAsync("Trimestral", price: 210_000m, durationDays: 90);
        var endsOn = Today.AddDays(10);
        var memberId = await ActiveMemberAsync(gym, endsOn);

        // El panel antes mandaba el pago y despues un PUT con "hoy + duracion", que pisaba lo que el
        // servidor acababa de calcular: el socio perdia los diez dias que le quedaban.
        await gym.PostAsync("/api/finance/payments", new
        {
            memberId,
            amount = 210_000m,
            paymentMethod = "Efectivo",
            paidAt = Today,
            planName = "Trimestral"
        });

        var member = await MemberAsync(gym, memberId);
        Assert.Equal(endsOn.AddDays(90), Date(member, "endDate"));
        Assert.Equal("Trimestral", member.GetProperty("planName").GetString());
    }

    [Fact]
    public async Task Renewing_onto_a_plan_that_does_not_exist_is_rejected_and_creates_nothing()
    {
        using var gym = await _fixture.RegisterGymAsync("Renueva");
        var memberId = await ActiveMemberAsync(gym, Today.AddDays(5));

        using var response = await gym.TryPostAsync("/api/finance/payments", new
        {
            memberId,
            amount = 80_000m,
            paidAt = Today,
            planName = "Mensaul"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var plans = await gym.GetAsync("/api/plans");
        Assert.DoesNotContain(plans.EnumerateArray(), p => p.GetProperty("name").GetString() == "Mensaul");
        Assert.Empty((await gym.GetAsync("/api/finance/summary")).GetProperty("recentPayments").EnumerateArray());
    }

    [Fact]
    public async Task Changing_the_membership_to_an_unknown_plan_no_longer_creates_a_free_plan()
    {
        using var gym = await _fixture.RegisterGymAsync("Planes");
        var memberId = await ActiveMemberAsync(gym, Today.AddDays(5));

        using var response = await gym.TryPutAsync($"/api/members/{memberId}/membership", new
        {
            startDate = Today,
            endDate = Today.AddDays(30),
            planName = "Mensaul"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var plans = await gym.GetAsync("/api/plans");
        Assert.DoesNotContain(plans.EnumerateArray(), p => p.GetProperty("price").GetDecimal() == 0m);
    }

    // ---- cobros que no se duplican ------------------------------------------------------------

    [Fact]
    public async Task Retrying_a_payment_with_the_same_id_charges_and_renews_once()
    {
        using var gym = await _fixture.RegisterGymAsync("Doble");
        var endsOn = Today.AddDays(3);
        var memberId = await ActiveMemberAsync(gym, endsOn);
        var paymentId = Guid.NewGuid();
        var body = new { memberId, amount = 80_000m, paymentMethod = "Efectivo", paidAt = Today, paymentId };

        var first = await gym.PostAsync("/api/finance/payments", body);
        var second = await gym.PostAsync("/api/finance/payments", body);

        Assert.Equal(paymentId, first.GetGuid("id"));
        Assert.Equal(paymentId, second.GetGuid("id"));
        Assert.Equal(endsOn.AddDays(30), Date(await MemberAsync(gym, memberId), "endDate"));
        var summary = await gym.GetAsync("/api/finance/summary");
        Assert.Single(summary.GetProperty("recentPayments").EnumerateArray(), p => p.GetGuid("id") == paymentId);
    }

    [Fact]
    public async Task Submitting_a_registration_twice_with_the_same_id_creates_one_member()
    {
        using var gym = await _fixture.RegisterGymAsync("Doble");
        await gym.CreatePlanAsync("Mensual", price: 80_000m);
        var memberId = Guid.NewGuid();
        // Sin correo: el indice unico (TenantId, Email) no ayuda, que es justo el caso del walk-in.
        var body = new
        {
            memberId,
            fullName = "Sin Correo Repetido",
            planName = "Mensual",
            subscriptionValue = 80_000m,
            paymentStatus = "Paid",
            paymentAmount = 80_000m,
            paymentMethod = "Efectivo"
        };

        await gym.PostAsync("/api/members", body);
        await gym.PostAsync("/api/members", body);

        var members = await gym.GetAsync("/api/members");
        Assert.Single(members.EnumerateArray(), m => m.GetProperty("fullName").GetString() == "Sin Correo Repetido");
        var summary = await gym.GetAsync("/api/finance/summary");
        Assert.Single(summary.GetProperty("recentPayments").EnumerateArray());
    }

    // ---- dinero que se puede corregir ---------------------------------------------------------

    [Fact]
    public async Task Voiding_a_renewal_removes_the_income_and_gives_back_the_old_dates()
    {
        using var gym = await _fixture.RegisterGymAsync("Anular");
        var endsOn = Today.AddDays(4);
        var memberId = await ActiveMemberAsync(gym, endsOn);
        var payment = await gym.PostAsync("/api/finance/payments", new { memberId, amount = 80_000m, paidAt = Today });

        using var response = await gym.TryDeleteAsync($"/api/finance/payments/{payment.GetGuid("id")}");
        await response.ShouldBeSuccessAsync("void payment");
        var result = await response.ReadJsonAsync();

        Assert.True(result.GetProperty("membershipReverted").GetBoolean());
        Assert.Equal(endsOn, Date(await MemberAsync(gym, memberId), "endDate"));
        var summary = await gym.GetAsync("/api/finance/summary");
        Assert.DoesNotContain(summary.GetProperty("recentPayments").EnumerateArray(), p => p.GetGuid("id") == payment.GetGuid("id"));
        Assert.Equal(0m, summary.GetProperty("currentMonthRevenue").GetDecimal());
    }

    [Fact]
    public async Task Voiding_an_older_payment_does_not_undo_a_later_renewal()
    {
        using var gym = await _fixture.RegisterGymAsync("Anular");
        var endsOn = Today.AddDays(4);
        var memberId = await ActiveMemberAsync(gym, endsOn);
        var first = await gym.PostAsync("/api/finance/payments", new { memberId, amount = 80_000m, paidAt = Today });
        await gym.PostAsync("/api/finance/payments", new { memberId, amount = 80_000m, paidAt = Today });

        using var response = await gym.TryDeleteAsync($"/api/finance/payments/{first.GetGuid("id")}");
        var result = await response.ReadJsonAsync();

        // El segundo pago movio la mensualidad despues: devolverla a las fechas del primero borraria
        // un mes que si se cobro. Se avisa en lugar de adivinar.
        Assert.False(result.GetProperty("membershipReverted").GetBoolean());
        Assert.Equal(endsOn.AddDays(60), Date(await MemberAsync(gym, memberId), "endDate"));
    }

    [Fact]
    public async Task A_receivable_can_be_collected_and_leaves_the_portfolio_without_a_second_period()
    {
        using var gym = await _fixture.RegisterGymAsync("Cartera");
        await gym.CreatePlanAsync("Mensual", price: 80_000m);
        var created = await gym.PostAsync("/api/members", new
        {
            fullName = "Debe Plata",
            planName = "Mensual",
            subscriptionValue = 80_000m,
            startDate = Today,
            paymentStatus = "Pending",
            paymentAmount = 80_000m
        });
        var memberId = created.GetGuid("memberId");
        var endBefore = Date(await MemberAsync(gym, memberId), "endDate");

        var receivable = Assert.Single((await gym.GetAsync("/api/finance/summary")).GetProperty("accountsReceivable").EnumerateArray());
        await gym.PostAsync($"/api/finance/payments/{receivable.GetGuid("receivableId")}/collect", new { paymentMethod = "Nequi" });

        var summary = await gym.GetAsync("/api/finance/summary");
        Assert.Empty(summary.GetProperty("accountsReceivable").EnumerateArray());
        Assert.Equal(80_000m, summary.GetProperty("currentMonthRevenue").GetDecimal());
        // Lo pendiente era el periodo que ya tenia: cobrarlo no regala otro.
        Assert.Equal(endBefore, Date(await MemberAsync(gym, memberId), "endDate"));
    }

    [Fact]
    public async Task Receivables_of_members_who_left_drop_out_of_the_portfolio()
    {
        using var gym = await _fixture.RegisterGymAsync("Cartera");
        await gym.CreatePlanAsync("Mensual", price: 80_000m);
        var created = await gym.PostAsync("/api/members", new
        {
            fullName = "Se Fue",
            planName = "Mensual",
            subscriptionValue = 80_000m,
            paymentStatus = "Pending",
            paymentAmount = 80_000m
        });

        using var _ = await gym.TryDeleteAsync($"/api/members/{created.GetGuid("memberId")}");

        Assert.Empty((await gym.GetAsync("/api/finance/summary")).GetProperty("accountsReceivable").EnumerateArray());
    }

    [Fact]
    public async Task A_voided_expense_leaves_the_totals()
    {
        using var gym = await _fixture.RegisterGymAsync("Gastos");
        var expense = await gym.PostAsync("/api/finance/expenses", new { category = "Arriendo", amount = 500_000m, expenseDate = Today });

        using var response = await gym.TryDeleteAsync($"/api/finance/expenses/{expense.GetGuid("id")}");
        await response.ShouldBeSuccessAsync("void expense");

        var summary = await gym.GetAsync("/api/finance/summary");
        Assert.Equal(0m, summary.GetProperty("currentMonthExpenses").GetDecimal());
        Assert.Empty(summary.GetProperty("recentExpenses").EnumerateArray());
    }

    [Fact]
    public async Task One_gym_cannot_void_another_gyms_payment()
    {
        using var alfa = await _fixture.RegisterGymAsync("AnularAlfa");
        using var beta = await _fixture.RegisterGymAsync("AnularBeta");
        var memberId = await ActiveMemberAsync(alfa, Today.AddDays(4));
        var payment = await alfa.PostAsync("/api/finance/payments", new { memberId, amount = 80_000m, paidAt = Today });

        using var response = await beta.TryDeleteAsync($"/api/finance/payments/{payment.GetGuid("id")}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains((await alfa.GetAsync("/api/finance/summary")).GetProperty("recentPayments").EnumerateArray(),
            p => p.GetGuid("id") == payment.GetGuid("id"));
    }

    // ---- roles --------------------------------------------------------------------------------

    [Theory]
    [InlineData("trainer")]
    [InlineData("reception")]
    public async Task Only_owner_and_admin_reach_finances_operations_and_gym_settings(string role)
    {
        using var gym = await _fixture.RegisterGymAsync("Roles");
        using var staff = await TrainingFixtures.StaffClientAsync(_fixture, gym, role);

        foreach (var url in new[] { "/api/finance/summary", "/api/operations", "/api/billing" })
        {
            using var read = await staff.GetAsync(url);
            Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        }

        using var rename = await staff.PutAsJsonAsync("/api/gym", new { gymName = "Tomado" }, Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, rename.StatusCode);
        using var plan = await staff.PostAsJsonAsync("/api/plans", new { name = "Gratis", price = 0, durationDays = 30 }, Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, plan.StatusCode);

        // Leer los planes si: recepcion los necesita para inscribir.
        using var plans = await staff.GetAsync("/api/plans");
        Assert.Equal(HttpStatusCode.OK, plans.StatusCode);
    }

    [Fact]
    public async Task Reception_runs_the_front_desk_and_the_trainer_does_not()
    {
        using var gym = await _fixture.RegisterGymAsync("Mostrador");
        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");
        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "trainer");

        Assert.Equal(HttpStatusCode.OK, (await reception.GetAsync("/api/check-ins/recent")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reception.GetAsync("/api/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await trainer.GetAsync("/api/check-ins/recent")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await trainer.GetAsync("/api/products")).StatusCode);
    }

    [Fact]
    public async Task An_admin_can_neither_create_an_owner_nor_switch_off_the_real_one()
    {
        using var gym = await _fixture.RegisterGymAsync("Dueno");
        using var admin = await TrainingFixtures.StaffClientAsync(_fixture, gym, "admin");

        using var createOwner = await admin.PostAsJsonAsync("/api/staff", new
        {
            name = "Dueno Nuevo",
            email = $"{Guid.NewGuid():N}@staff.test",
            role = "owner",
            password = "StaffPassword123!"
        }, Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, createOwner.StatusCode);

        using var toggleOwner = await admin.PostAsync($"/api/staff/{gym.OwnerUserId}/toggle", null);
        Assert.Equal(HttpStatusCode.Forbidden, toggleOwner.StatusCode);

        // Lo que si le toca: el personal de mostrador.
        using var createReception = await admin.PostAsJsonAsync("/api/staff", new
        {
            name = "Recepcion Nueva",
            email = $"{Guid.NewGuid():N}@staff.test",
            role = "reception",
            password = "StaffPassword123!"
        }, Json.Options);
        Assert.Equal(HttpStatusCode.OK, createReception.StatusCode);
    }

    // ---- sesiones -----------------------------------------------------------------------------

    [Fact]
    public async Task Deactivating_a_staff_account_closes_its_open_session_at_once()
    {
        using var gym = await _fixture.RegisterGymAsync("Sesion");
        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "reception");
        Assert.Equal(HttpStatusCode.OK, (await reception.GetAsync("/api/members")).StatusCode);

        var staff = await gym.GetAsync("/api/staff");
        var receptionId = staff.EnumerateArray().Single(s => s.GetProperty("role").GetString() == "reception").GetGuid("id");
        await gym.PostAsync($"/api/staff/{receptionId}/toggle", new { });

        // Antes el token seguia valiendo hasta 12 horas: la lista de socios y lo demas seguian abiertos.
        Assert.Equal(HttpStatusCode.Unauthorized, (await reception.GetAsync("/api/members")).StatusCode);
    }

    [Fact]
    public async Task Resetting_a_password_lifts_the_lockout_and_closes_old_sessions()
    {
        using var gym = await _fixture.RegisterGymAsync("Reset");
        const string rawToken = "token-de-prueba-para-reset";

        await using (var db = _fixture.Database.CreateInspectionContext())
        {
            var owner = await db.Users.SingleAsync(u => u.Id == gym.OwnerUserId);
            owner.LockoutEndsAt = DateTimeOffset.UtcNow.AddMinutes(30);
            db.UserTokens.Add(new UserToken
            {
                Id = Guid.NewGuid(),
                UserId = owner.Id,
                TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant(),
                Purpose = UserTokenPurpose.PasswordReset,
                ExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
            });
            await db.SaveChangesAsync();
        }

        using var anonymous = _fixture.CreateAnonymousClient();
        using var reset = await anonymous.PostAsJsonAsync("/api/auth/reset-password",
            new { token = rawToken, password = "NuevaClave2026!" }, Json.Options);
        await reset.ShouldBeSuccessAsync("reset password");

        using var login = await anonymous.PostAsJsonAsync("/api/auth/login",
            new { email = gym.OwnerEmail, password = "NuevaClave2026!" }, Json.Options);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        // El token de antes del cambio — el que tendria quien robo la contrasena — ya no abre nada.
        Assert.Equal(HttpStatusCode.Unauthorized, (await gym.TryGetAsync("/api/members")).StatusCode);
    }

    // ---- inventario y clases ------------------------------------------------------------------

    [Fact]
    public async Task Two_simultaneous_sales_both_come_off_the_stock()
    {
        using var gym = await _fixture.RegisterGymAsync("Stock");
        var productId = await gym.CreateProductAsync("PROT-01", "Proteina", stock: 40);

        // Las dos pantallas veian 40 y mandaban 39: el stock quedaba en 39 en lugar de 38.
        await Task.WhenAll(
            gym.PutAsync($"/api/products/{productId}/stock", new { delta = -1 }),
            gym.PutAsync($"/api/products/{productId}/stock", new { delta = -1 }));

        var products = await gym.GetAsync("/api/products");
        Assert.Equal(38, products.EnumerateArray().Single(p => p.GetGuid("id") == productId).GetProperty("stock").GetInt32());
    }

    [Fact]
    public async Task The_last_place_in_a_class_goes_to_one_member_only()
    {
        using var gym = await _fixture.RegisterGymAsync("Cupo");
        var gymClass = await gym.PostAsync("/api/classes", new
        {
            name = "Spinning",
            coach = "Coach",
            date = Today.AddDays(1),
            time = "18:00",
            duration = 45,
            capacity = 1,
            room = "Salon 1"
        });
        var classId = gymClass.GetGuid("id");
        var first = await ActiveMemberAsync(gym, Today.AddDays(20));
        var second = await gym.CreateMemberAsync("Segunda Persona", "Mensual", 80_000m);

        var responses = await Task.WhenAll(
            gym.TryPostAsync("/api/classes/reservations", new { classId, memberId = first }),
            gym.TryPostAsync("/api/classes/reservations", new { classId, memberId = second }));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    // ---- helpers ------------------------------------------------------------------------------

    private static async Task<Guid> ActiveMemberAsync(GymSession gym, DateOnly endsOn)
    {
        using (var plans = await gym.TryGetAsync("/api/plans"))
        {
            var existing = await plans.ReadJsonAsync();
            if (!existing.EnumerateArray().Any(p => p.GetProperty("name").GetString() == "Mensual"))
            {
                await gym.CreatePlanAsync("Mensual", price: 80_000m, durationDays: 30);
            }
        }

        var memberId = await gym.CreateMemberAsync($"Socio {Guid.NewGuid():N}"[..14], "Mensual", 80_000m);
        await gym.PutAsync($"/api/members/{memberId}/membership", new
        {
            startDate = endsOn.AddDays(-30),
            endDate = endsOn,
            planName = "Mensual"
        });

        return memberId;
    }

    private static async Task<JsonElement> MemberAsync(GymSession gym, Guid memberId)
    {
        var members = await gym.GetAsync("/api/members");
        return members.EnumerateArray().Single(item => item.GetGuid("memberId") == memberId);
    }

    private static DateOnly Date(JsonElement member, string property) =>
        DateOnly.ParseExact(member.GetProperty(property).GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
