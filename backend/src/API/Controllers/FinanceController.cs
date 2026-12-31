using System.Security.Claims;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Finance;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.API.Controllers;

[ApiController]
[Route("api/finance")]
// Finanzas es del propietario y del administrador, como en la navegacion (auth.js). Con TenantStaff un
// entrenador o recepcion leian todos los ingresos y las comisiones, y podian registrar pagos.
[Authorize(Policy = "GymAdmin")]
public sealed class FinanceController : ControllerBase
{
    private static readonly string[] MonthAbbreviations =
        { "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic" };

    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IGymClock _gymClock;

    public FinanceController(GymSaaSDbContext dbContext, ITenantProvider tenantProvider, IGymClock gymClock)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _gymClock = gymClock;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<FinanceSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var today = _gymClock.DateOf(now);
        // Los meses son los del calendario del gimnasio y empiezan a su medianoche, no a la de UTC: con
        // la de UTC, un pago de las 20:00 del ultimo dia del mes contaba como ingreso del mes siguiente.
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var currentMonthStart = _gymClock.StartOf(thisMonth);
        var nextMonthStart = _gymClock.StartOf(thisMonth.AddMonths(1));
        var previousMonthStart = _gymClock.StartOf(thisMonth.AddMonths(-1));

        var paidPayments = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Paid && p.PaidAt != null && p.VoidedAt == null)
            .Include(p => p.Member)
            .Include(p => p.Subscription).ThenInclude(s => s!.Plan)
            .ToListAsync(cancellationToken);

        var expenses = await _dbContext.Expenses.AsNoTracking().Where(e => e.VoidedAt == null).ToListAsync(cancellationToken);
        var memberCreationDates = await _dbContext.Members
            .AsNoTracking()
            .Select(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

        var currentMonthRevenue = paidPayments
            .Where(p => p.PaidAt >= currentMonthStart && p.PaidAt < nextMonthStart)
            .Sum(p => p.Amount);
        var previousMonthRevenue = paidPayments
            .Where(p => p.PaidAt >= previousMonthStart && p.PaidAt < currentMonthStart)
            .Sum(p => p.Amount);
        var currentMonthPaidPayments = paidPayments
            .Count(p => p.PaidAt >= currentMonthStart && p.PaidAt < nextMonthStart);
        var currentMonthExpenses = expenses
            .Where(e => e.ExpenseDate.Year == today.Year && e.ExpenseDate.Month == today.Month)
            .Sum(e => e.Amount);

        var monthlyRevenue = new List<MonthlyPointDto>();
        for (var i = 0; i < 6; i++)
        {
            var month = thisMonth.AddMonths(i - 5);
            var monthStart = _gymClock.StartOf(month);
            var monthEnd = _gymClock.StartOf(month.AddMonths(1));
            var revenue = paidPayments.Where(p => p.PaidAt >= monthStart && p.PaidAt < monthEnd).Sum(p => p.Amount);
            var monthExpenses = expenses
                .Where(e => e.ExpenseDate.Year == month.Year && e.ExpenseDate.Month == month.Month)
                .Sum(e => e.Amount);
            var users = memberCreationDates.Count(created => created < monthEnd);
            monthlyRevenue.Add(new MonthlyPointDto(MonthAbbreviations[month.Month - 1], revenue, monthExpenses, users));
        }

        // Historia mes a mes desde el primer movimiento registrado, para que el panel pueda
        // filtrar por año. Se calcula aqui y no en el frontend porque la linea de usuarios
        // cuenta todos los miembros, incluidos los dados de baja, y la lista que recibe el
        // frontend solo trae los activos: derivarla alli daria otro numero.
        var revenueByMonth = paidPayments
            .Where(p => p.PaidAt != null)
            .GroupBy(p =>
            {
                var day = _gymClock.DateOf(p.PaidAt!.Value);
                return (day.Year, day.Month);
            })
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        var expensesByMonth = expenses
            .GroupBy(e => (e.ExpenseDate.Year, e.ExpenseDate.Month))
            .ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        var monthlyHistory = new List<MonthlyHistoryPointDto>();
        var firstMovement = revenueByMonth.Keys
            .Concat(expensesByMonth.Keys)
            .Select(key => new DateOnly(key.Year, key.Month, 1))
            .DefaultIfEmpty(thisMonth)
            .Min();

        // La cuenta puede existir desde antes del primer pago (un gimnasio que se registra en
        // noviembre y empieza a cobrar en enero). El filtro por año debe ofrecer todos los años
        // desde que se adquirio la cuenta, asi que la historia arranca en el mas antiguo de los
        // dos. Un año sin movimiento es un dato en si mismo, no un boton vacio.
        var gymCreatedAt = await _dbContext.Gyms
            .AsNoTracking()
            .Where(g => g.Id == _tenantProvider.CurrentTenantId)
            .Select(g => (DateTimeOffset?)g.CreatedAt)
            .SingleOrDefaultAsync(cancellationToken);

        // Nunca pasa del mes actual: ni un movimiento con fecha futura ni una fecha de alta
        // desplazada deben dibujar meses que todavia no han ocurrido.
        var gymCreatedMonth = gymCreatedAt is { } created
            ? new DateOnly(_gymClock.DateOf(created).Year, _gymClock.DateOf(created).Month, 1)
            : thisMonth;
        var earliest = new[] { firstMovement, gymCreatedMonth, thisMonth }.Min();
        // Arranca en enero de ese año: al filtrar por año se espera el año completo y dos
        // años comparables entre si, no un 2025 que empieza en marzo porque ese fue el
        // primer pago. El año en curso se corta solo, al llegar al mes actual.
        var historyStart = new DateOnly(earliest.Year, 1, 1);
        for (var month = historyStart; month <= thisMonth; month = month.AddMonths(1))
        {
            var key = (month.Year, month.Month);
            var monthEnd = _gymClock.StartOf(month.AddMonths(1));
            monthlyHistory.Add(new MonthlyHistoryPointDto(
                month.Year,
                month.Month,
                MonthAbbreviations[month.Month - 1],
                revenueByMonth.TryGetValue(key, out var monthRevenue) ? monthRevenue : 0m,
                expensesByMonth.TryGetValue(key, out var monthTotal) ? monthTotal : 0m,
                memberCreationDates.Count(created => created < monthEnd)));
        }

        // Sin los socios dados de baja: alguien que se fue hace un año no es cartera que se vaya a cobrar.
        var accountsReceivable = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Pending && p.VoidedAt == null && p.Member!.IsActive)
            .Include(p => p.Member)
            .Include(p => p.Subscription).ThenInclude(s => s!.Plan)
            .OrderBy(p => p.CreatedAt)
            .Select(p => new ReceivableDto(
                p.Id,
                p.Member == null ? "Miembro" : p.Member.FirstName + " " + p.Member.LastName,
                p.Subscription == null || p.Subscription.Plan == null ? null : p.Subscription.Plan.Name,
                p.Amount,
                p.Subscription == null ? (DateOnly?)null : p.Subscription.EndDate))
            .ToListAsync(cancellationToken);

        // Not truncated: the frontend derives analytics (average ticket, revenue by plan and by
        // payment method) and per-category expense totals from these lists, so a Take(n) here
        // would silently skew those numbers.
        var recentPayments = paidPayments
            .OrderByDescending(p => p.PaidAt)
            .Select(p => new FinanceRecentPaymentDto(
                p.Id,
                p.Member == null ? "Miembro" : p.Member.FullName,
                p.Subscription?.Plan?.Name,
                p.Amount,
                p.Currency,
                p.Provider ?? string.Empty,
                p.Status.ToString(),
                p.CreatedAt,
                p.PaidAt))
            .ToList();

        var recentExpenses = expenses
            .OrderByDescending(e => e.ExpenseDate).ThenByDescending(e => e.CreatedAt)
            .Select(e => new ExpenseDto(e.Id, e.Category, e.Description, e.Amount, e.ExpenseDate, e.PaymentMethod, e.Provider, e.CreatedAt))
            .ToList();

        var categoryTotals = expenses
            .GroupBy(e => e.Category)
            .Select(g => new CategoryExpenseTotalDto(
                g.Key,
                g.Where(e => e.ExpenseDate.Year == today.Year && e.ExpenseDate.Month == today.Month).Sum(e => e.Amount),
                g.Where(e => e.ExpenseDate.Year == today.Year).Sum(e => e.Amount)))
            .OrderBy(c => c.Category)
            .ToList();

        return Ok(new FinanceSummaryDto(
            currentMonthRevenue,
            previousMonthRevenue,
            currentMonthExpenses,
            currentMonthPaidPayments,
            monthlyRevenue,
            accountsReceivable,
            recentPayments,
            recentExpenses,
            categoryTotals,
            monthlyHistory));
    }

    [HttpPost("payments")]
    public async Task<ActionResult<FinanceRecentPaymentDto>> RegisterPayment(RegisterPaymentRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0)
        {
            return BadRequest("El monto del pago debe ser mayor a cero.");
        }

        // Una fecha futura no era solo un dato raro: la renovacion se ancla en ella, y un 2027 escrito
        // por error dejaba StartDate en el futuro. IsCurrentlyActive exige StartDate <= hoy, asi que el
        // socio quedaba rechazado en la puerta justo despues de pagar, y el ingreso caia en un mes que
        // el historial de GetSummary no alcanza: invisible en la grafica y presente en "Pagos recientes".
        if (request.PaidAt.HasValue && request.PaidAt.Value > _gymClock.Today)
        {
            return BadRequest("La fecha del pago no puede ser futura.");
        }

        // Reintento de un cobro que ya entro: se devuelve el mismo pago y no se renueva otra vez.
        if (request.PaymentId is Guid paymentId && paymentId != Guid.Empty)
        {
            var existing = await _dbContext.Payments
                .AsNoTracking()
                .Include(p => p.Member)
                .Include(p => p.Subscription).ThenInclude(s => s!.Plan)
                .SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

            if (existing is not null)
            {
                return existing.MemberId == request.MemberId
                    ? Ok(ToDto(existing))
                    : Conflict("Ese identificador de pago ya se uso para otro socio.");
            }
        }

        var member = await _dbContext.Members
            .Include(m => m.Subscriptions).ThenInclude(s => s.Plan)
            .SingleOrDefaultAsync(m => m.Id == request.MemberId && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound("El miembro no existe.");
        }

        var subscription = member.Subscriptions
            .OrderByDescending(s => s.EndDate).ThenByDescending(s => s.CreatedAt)
            .FirstOrDefault();

        if (subscription is null)
        {
            return Conflict("El miembro no tiene una mensualidad para asociar el pago.");
        }

        // Cambio de plan al renovar. Solo a un plan que exista: crear uno por un nombre mal escrito
        // dejaba un plan a $0 en la lista de todos.
        var requestedPlan = request.PlanName?.Trim();
        if (!string.IsNullOrEmpty(requestedPlan)
            && !string.Equals(subscription.Plan?.Name, requestedPlan, StringComparison.OrdinalIgnoreCase))
        {
            var lowered = requestedPlan.ToLower();
            var newPlan = await _dbContext.Plans
                .Where(p => p.IsActive && p.Name.ToLower() == lowered)
                .FirstOrDefaultAsync(cancellationToken);

            if (newPlan is null)
            {
                return BadRequest($"El plan \"{requestedPlan}\" no existe o esta inactivo.");
            }

            subscription.PlanId = newPlan.Id;
            subscription.Plan = newPlan;
        }

        var today = _gymClock.Today;
        var paidAt = request.PaidAt.HasValue
            // La fecha elegida se guarda como la medianoche del gimnasio. Antes era la medianoche UTC,
            // que en Colombia son las 19:00 del dia anterior: el pago se mostraba con la fecha de ayer
            // y, el dia 1, caia en el mes anterior.
            ? _gymClock.StartOf(request.PaidAt.Value)
            : DateTimeOffset.UtcNow;

        var payment = new Payment
        {
            Id = request.PaymentId is Guid requestedId && requestedId != Guid.Empty ? requestedId : Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            MemberId = member.Id,
            SubscriptionId = subscription.Id,
            Amount = request.Amount,
            Currency = subscription.Plan?.Currency ?? "COP",
            Status = PaymentStatus.Paid,
            Provider = string.IsNullOrWhiteSpace(request.PaymentMethod) ? null : request.PaymentMethod.Trim(),
            PaidAt = paidAt
        };
        _dbContext.Payments.Add(payment);

        // Registering a payment renews the membership, and reactivates it if it was suspended.
        var durationDays = subscription.Plan?.DurationDays ?? 30;
        // La fecha que eligio recepcion, o hoy en el calendario del gimnasio. No se saca de paidAt: sin
        // fecha elegida es "ahora" en UTC, y un pago de las 20:00 en Colombia contaba como de manana.
        var paidOn = request.PaidAt ?? today;

        // This used to be gated on the membership being expired or suspended, so an active one fell
        // straight through: the payment was recorded and counted as income, and the dates never
        // moved. A member renewing on time — which is what every gym asks them to do — paid for a
        // month and got nothing, then was refused at the door holding a receipt.
        //
        // The new period is anchored on whichever comes later, the day the money arrived or the day
        // the current period ends. Anchoring on "today" alone let a receptionist catching up on last
        // week's paperwork hand out a week of free membership; anchoring on the payment date alone
        // swallowed days the member had already paid for.
        var renewalStart = paidOn > subscription.EndDate ? paidOn : subscription.EndDate;

        payment.PreviousStartDate = subscription.StartDate;
        payment.PreviousEndDate = subscription.EndDate;
        payment.PreviousSubscriptionStatus = subscription.Status;

        if (subscription.EndDate < today)
        {
            // Only a lapsed membership opens a new period. For one that is still running, the
            // member is mid-period and the start must stay where it is: moving it to the anchor
            // would put StartDate in the future, and IsCurrentlyActive requires StartDate <= today,
            // so paying early would lock the member out until their old end date came around.
            subscription.StartDate = renewalStart;
        }

        subscription.EndDate = renewalStart.AddDays(durationDays);
        subscription.Status = SubscriptionStatus.Active;
        subscription.ActivatedAt = DateTimeOffset.UtcNow;
        payment.RenewedEndDate = subscription.EndDate;

        await _dbContext.SaveChangesAsync(cancellationToken);

        payment.Member = member;
        payment.Subscription = subscription;
        return Ok(ToDto(payment));
    }

    /// <summary>
    /// Cobra una cuenta por cobrar. El pago pendiente pasa a pagado con la fecha y el metodo de hoy (o
    /// los elegidos) y sale de la cartera. No renueva: lo pendiente era el periodo que el socio ya tiene.
    /// <para>
    /// Antes la unica salida era registrar un pago nuevo, que dejaba el pendiente para siempre en la
    /// cartera y ademas le regalaba al socio un segundo periodo.
    /// </para>
    /// </summary>
    [HttpPost("payments/{id:guid}/collect")]
    public async Task<ActionResult<FinanceRecentPaymentDto>> CollectReceivable(
        Guid id,
        CollectReceivableRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PaidAt.HasValue && request.PaidAt.Value > _gymClock.Today)
        {
            return BadRequest("La fecha del pago no puede ser futura.");
        }

        var payment = await _dbContext.Payments
            .Include(p => p.Member)
            .Include(p => p.Subscription).ThenInclude(s => s!.Plan)
            .SingleOrDefaultAsync(p => p.Id == id && p.VoidedAt == null, cancellationToken);

        if (payment is null)
        {
            return NotFound("La cuenta por cobrar no existe.");
        }

        // Cobrarla dos veces (doble clic) no es un error: ya esta pagada, se devuelve como esta.
        if (payment.Status == PaymentStatus.Paid)
        {
            return Ok(ToDto(payment));
        }

        if (payment.Status != PaymentStatus.Pending)
        {
            return Conflict("Este pago no esta pendiente.");
        }

        payment.Status = PaymentStatus.Paid;
        payment.PaidAt = request.PaidAt.HasValue ? _gymClock.StartOf(request.PaidAt.Value) : DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.PaymentMethod))
        {
            payment.Provider = request.PaymentMethod.Trim();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(ToDto(payment));
    }

    /// <summary>
    /// Anula un pago (o una cuenta por cobrar). Deja de contar como ingreso y desaparece de Finanzas, pero
    /// la fila se conserva con quien la anulo y cuando.
    /// <para>
    /// Si el pago fue una renovacion y ningun pago posterior volvio a mover la mensualidad, las fechas
    /// vuelven a las de antes: anular un cobro hecho por error no puede dejarle al socio el mes gratis.
    /// Si otro pago la movio despues, las fechas se quedan y el cliente lo avisa.
    /// </para>
    /// </summary>
    [HttpDelete("payments/{id:guid}")]
    public async Task<ActionResult<VoidResultDto>> VoidPayment(Guid id, CancellationToken cancellationToken)
    {
        var payment = await _dbContext.Payments
            .Include(p => p.Subscription)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (payment is null)
        {
            return NotFound("El pago no existe.");
        }

        if (payment.VoidedAt is not null)
        {
            return Ok(new VoidResultDto(payment.Id, MembershipReverted: false));
        }

        payment.VoidedAt = DateTimeOffset.UtcNow;
        payment.VoidedBy = CurrentUserName;

        var reverted = false;
        var subscription = payment.Subscription;
        if (subscription is not null
            && payment.PreviousEndDate is DateOnly previousEnd
            && payment.RenewedEndDate == subscription.EndDate)
        {
            subscription.StartDate = payment.PreviousStartDate ?? subscription.StartDate;
            subscription.EndDate = previousEnd;
            if (subscription.Status is not SubscriptionStatus.Cancelled)
            {
                subscription.Status = payment.PreviousSubscriptionStatus ?? subscription.Status;
                if (subscription.Status == SubscriptionStatus.Active && subscription.EndDate < _gymClock.Today)
                {
                    subscription.Status = SubscriptionStatus.Expired;
                }
            }

            reverted = true;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new VoidResultDto(payment.Id, reverted));
    }

    /// <summary>Anula un gasto: sale de los totales y del presupuesto, la fila se conserva.</summary>
    [HttpDelete("expenses/{id:guid}")]
    public async Task<IActionResult> VoidExpense(Guid id, CancellationToken cancellationToken)
    {
        var expense = await _dbContext.Expenses.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (expense is null)
        {
            return NotFound("El gasto no existe.");
        }

        if (expense.VoidedAt is null)
        {
            expense.VoidedAt = DateTimeOffset.UtcNow;
            expense.VoidedBy = CurrentUserName;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    private string CurrentUserName => User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";

    private static FinanceRecentPaymentDto ToDto(Payment payment) =>
        new(
            payment.Id,
            payment.Member?.FullName ?? "Miembro",
            payment.Subscription?.Plan?.Name,
            payment.Amount,
            payment.Currency,
            payment.Provider ?? string.Empty,
            payment.Status.ToString(),
            payment.CreatedAt,
            payment.PaidAt);

    [HttpPost("expenses")]
    public async Task<ActionResult<ExpenseDto>> RegisterExpense(RegisterExpenseRequest request, CancellationToken cancellationToken)
    {
        var category = (request.Category ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(category))
        {
            return BadRequest("La categoria del gasto es obligatoria.");
        }

        if (request.Amount <= 0)
        {
            return BadRequest("El monto del gasto debe ser mayor a cero.");
        }

        if (request.ExpenseDate.HasValue && request.ExpenseDate.Value > _gymClock.Today)
        {
            return BadRequest("La fecha del gasto no puede ser futura.");
        }

        if (request.ExpenseId is Guid expenseId && expenseId != Guid.Empty)
        {
            var existing = await _dbContext.Expenses.AsNoTracking().SingleOrDefaultAsync(e => e.Id == expenseId, cancellationToken);
            if (existing is not null)
            {
                return Ok(new ExpenseDto(existing.Id, existing.Category, existing.Description, existing.Amount, existing.ExpenseDate, existing.PaymentMethod, existing.Provider, existing.CreatedAt));
            }
        }

        var expense = new Expense
        {
            Id = request.ExpenseId is Guid requestedId && requestedId != Guid.Empty ? requestedId : Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            Category = category,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Amount = request.Amount,
            Currency = "COP",
            ExpenseDate = request.ExpenseDate ?? _gymClock.Today,
            PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? null : request.PaymentMethod.Trim(),
            Provider = string.IsNullOrWhiteSpace(request.Provider) ? null : request.Provider.Trim()
        };
        _dbContext.Expenses.Add(expense);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new ExpenseDto(expense.Id, expense.Category, expense.Description, expense.Amount, expense.ExpenseDate, expense.PaymentMethod, expense.Provider, expense.CreatedAt));
    }
}
