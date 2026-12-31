using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Operations;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.API.Controllers;

[ApiController]
[Route("api/operations")]
[Authorize(Policy = "GymAdmin")]
public sealed class OperationsController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IGymClock _gymClock;

    public OperationsController(GymSaaSDbContext dbContext, ITenantProvider tenantProvider, IGymClock gymClock)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _gymClock = gymClock;
    }

    [HttpGet]
    public async Task<ActionResult<OperationsDataDto>> GetAll(CancellationToken cancellationToken)
    {
        var today = _gymClock.Today;
        var budgetEntities = await _dbContext.Budgets.AsNoTracking().OrderBy(b => b.Category).ToListAsync(cancellationToken);

        var monthExpensesByCategory = await _dbContext.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate.Year == today.Year && e.ExpenseDate.Month == today.Month)
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Spent = g.Sum(e => e.Amount) })
            .ToListAsync(cancellationToken);

        var budgets = budgetEntities
            .Select(b => new BudgetDto(
                b.Id,
                b.Category,
                b.MonthlyLimit,
                monthExpensesByCategory.FirstOrDefault(x => x.Category == b.Category)?.Spent ?? 0m))
            .ToList();

        // Solo lo vigente. Las maquinas dadas de baja siguen en la tabla porque la baja es logica
        // (los ejercicios de la biblioteca pueden apuntar a ellas), pero un inventario de
        // mantenimiento que las siguiera listando pediria revisar equipos que ya no estan.
        var equipment = await _dbContext.Equipment
            .AsNoTracking()
            .Where(e => e.IsActive)
            .OrderBy(e => e.Name)
            .Select(e => new EquipmentDto(e.Id, e.Name, e.Category, e.Status, e.NextMaintenance))
            .ToListAsync(cancellationToken);

        var shifts = await _dbContext.Shifts
            .AsNoTracking()
            .OrderByDescending(s => s.Date)
            .Select(s => new ShiftDto(s.Id, s.Employee, s.Role, s.Date, s.StartTime, s.EndTime, s.Commission))
            .ToListAsync(cancellationToken);

        return Ok(new OperationsDataDto(budgets, equipment, shifts));
    }

    [HttpPut("budgets")]
    public async Task<ActionResult<BudgetDto>> SaveBudget(SaveBudgetRequest request, CancellationToken cancellationToken)
    {
        var category = (request.Category ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(category))
        {
            return BadRequest("La categoria del presupuesto es obligatoria.");
        }

        var budget = await _dbContext.Budgets.SingleOrDefaultAsync(b => b.Category == category, cancellationToken);
        if (budget is null)
        {
            budget = new Budget
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantProvider.CurrentTenantId,
                Category = category
            };
            _dbContext.Budgets.Add(budget);
        }

        budget.MonthlyLimit = request.MonthlyLimit;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new BudgetDto(budget.Id, budget.Category, budget.MonthlyLimit, 0m));
    }

    [HttpPost("equipment")]
    public async Task<ActionResult<EquipmentDto>> SaveEquipment(SaveEquipmentRequest request, CancellationToken cancellationToken)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest("El nombre del equipo es obligatorio.");
        }

        Equipment? equipment = null;
        if (request.Id is Guid id && id != Guid.Empty)
        {
            equipment = await _dbContext.Equipment.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        }

        if (equipment is null)
        {
            equipment = new Equipment
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantProvider.CurrentTenantId,
                Name = name
            };
            _dbContext.Equipment.Add(equipment);
        }

        equipment.Name = name;
        equipment.Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim();
        // Normalizado contra el vocabulario de tres estados en lugar de guardarse tal cual. Antes
        // cualquier texto entraba en la columna, y ahora ese texto decide si el socio ve un ejercicio
        // como disponible: un cuarto estado inventado se leeria como "no usable" sin que nadie lo
        // hubiera pedido.
        equipment.Status = MachineRules.NormalizeStatus(request.Status) ?? MachineRules.Available;
        equipment.NextMaintenance = request.NextMaintenance;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new EquipmentDto(equipment.Id, equipment.Name, equipment.Category, equipment.Status, equipment.NextMaintenance));
    }

    [HttpPut("equipment/{id:guid}/status")]
    public async Task<ActionResult<EquipmentDto>> UpdateEquipmentStatus(Guid id, UpdateEquipmentStatusRequest request, CancellationToken cancellationToken)
    {
        var equipment = await _dbContext.Equipment.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (equipment is null)
        {
            return NotFound();
        }

        // Mismo motivo que en SaveEquipment. Se conserva el estado anterior en lugar de rechazar la
        // peticion, que es lo que ya hacia cuando el campo llegaba vacio.
        equipment.Status = MachineRules.NormalizeStatus(request.Status) ?? equipment.Status;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new EquipmentDto(equipment.Id, equipment.Name, equipment.Category, equipment.Status, equipment.NextMaintenance));
    }

    /// <summary>
    /// Baja logica desde julio 29 de 2026, cuando el equipo paso a ser tambien la maquina del
    /// dominio de entrenamiento. Antes era un DELETE fisico; tenia que cambiar porque la FK de
    /// ExerciseMachines es Restrict y borrar de verdad un equipo asociado a un ejercicio devolvia un
    /// 500. La pantalla de Operaciones no nota la diferencia: la fila desaparece de su listado igual.
    /// </summary>
    [HttpDelete("equipment/{id:guid}")]
    public async Task<IActionResult> DeleteEquipment(Guid id, CancellationToken cancellationToken)
    {
        var equipment = await _dbContext.Equipment.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (equipment is null)
        {
            return NotFound();
        }

        equipment.IsActive = false;
        equipment.Status = MachineRules.OutOfService;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("shifts")]
    public async Task<ActionResult<ShiftDto>> CreateShift(CreateShiftRequest request, CancellationToken cancellationToken)
    {
        var employee = (request.Employee ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(employee))
        {
            return BadRequest("El nombre del empleado es obligatorio.");
        }

        var shift = new Shift
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            Employee = employee,
            Role = string.IsNullOrWhiteSpace(request.Role) ? null : request.Role.Trim(),
            Date = request.Date,
            StartTime = (request.StartTime ?? string.Empty).Trim(),
            EndTime = (request.EndTime ?? string.Empty).Trim(),
            Commission = request.Commission
        };
        _dbContext.Shifts.Add(shift);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new ShiftDto(shift.Id, shift.Employee, shift.Role, shift.Date, shift.StartTime, shift.EndTime, shift.Commission));
    }

    [HttpDelete("shifts/{id:guid}")]
    public async Task<IActionResult> DeleteShift(Guid id, CancellationToken cancellationToken)
    {
        var shift = await _dbContext.Shifts.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (shift is null)
        {
            return NotFound();
        }

        _dbContext.Shifts.Remove(shift);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
