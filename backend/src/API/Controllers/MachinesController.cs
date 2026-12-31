using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Training;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.API.Controllers;

/// <summary>
/// El inventario de maquinas del gimnasio (modulo 5 de la especificacion).
/// <para>
/// Lee y escribe las mismas filas que <c>api/operations/equipment</c>: son una sola tabla, ver la
/// entidad <see cref="Equipment"/> para el porque. Este controlador existe aparte porque los
/// permisos no coinciden — la matriz 2.2 deja leer las maquinas a todos los roles, incluido el
/// socio, y <c>api/operations</c> devuelve en la misma respuesta los presupuestos y los turnos con
/// sus comisiones. Abrir ese endpoint al socio para que pueda ver donde esta la prensa habria
/// entregado la nomina con ella.
/// </para>
/// </summary>
[ApiController]
[Route("api/machines")]
public sealed class MachinesController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;

    public MachinesController(GymSaaSDbContext dbContext, ITenantProvider tenantProvider)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
    }

    /// <summary>
    /// El inventario. Por defecto solo las maquinas vigentes; <c>includeInactive=true</c> agrega las
    /// dadas de baja, que es lo unico que permite volver a activar una.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "TrainingRead")]
    public async Task<ActionResult<IReadOnlyList<MachineDto>>> GetAll(
        [FromQuery] bool includeInactive,
        [FromQuery] string? zone,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Equipment.AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(e => e.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(zone))
        {
            var wanted = zone.Trim();
            query = query.Where(e => e.Zone != null && e.Zone.ToLower() == wanted.ToLower());
        }

        var normalizedStatus = MachineRules.NormalizeStatus(status);
        if (normalizedStatus is not null)
        {
            query = query.Where(e => e.Status == normalizedStatus);
        }

        // El conteo de ejercicios se resuelve en la misma consulta para no hacer una por maquina.
        var machines = await query
            .OrderBy(e => e.Zone)
            .ThenBy(e => e.Name)
            .Select(e => new
            {
                Machine = e,
                ExerciseCount = _dbContext.ExerciseMachines.Count(em => em.MachineId == e.Id)
            })
            .ToListAsync(cancellationToken);

        return Ok(machines.Select(x => ToDto(x.Machine, x.ExerciseCount)).ToList());
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "TrainingRead")]
    public async Task<ActionResult<MachineDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var machine = await _dbContext.Equipment
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (machine is null)
        {
            return NotFound();
        }

        var exerciseCount = await _dbContext.ExerciseMachines
            .CountAsync(em => em.MachineId == id, cancellationToken);

        return Ok(ToDto(machine, exerciseCount));
    }

    /// <summary>Las zonas ya usadas, para ofrecerlas en el formulario sin inventar un catalogo aparte.</summary>
    [HttpGet("zones")]
    [Authorize(Policy = "TrainingRead")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetZones(CancellationToken cancellationToken)
    {
        var zones = await _dbContext.Equipment
            .AsNoTracking()
            .Where(e => e.IsActive && e.Zone != null && e.Zone != "")
            .Select(e => e.Zone!)
            .Distinct()
            .OrderBy(z => z)
            .ToListAsync(cancellationToken);

        return Ok(zones);
    }

    [HttpPost]
    [Authorize(Policy = "GymAdmin")]
    public async Task<ActionResult<MachineDto>> Save(SaveMachineRequest request, CancellationToken cancellationToken)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest("El nombre de la maquina es obligatorio.");
        }

        var code = MachineRules.NormalizeCode(request.InternalCode);
        if (code is not null && code.Length > MachineRules.CodeMaxLength)
        {
            return BadRequest($"El codigo interno no puede superar {MachineRules.CodeMaxLength} caracteres.");
        }

        var units = request.Units ?? 1;
        if (units < 1 || units > MachineRules.MaxUnits)
        {
            return BadRequest($"Las unidades deben estar entre 1 y {MachineRules.MaxUnits}.");
        }

        var status = MachineRules.NormalizeStatus(request.Status) ?? MachineRules.Available;

        Equipment? machine = null;
        if (request.Id is Guid id && id != Guid.Empty)
        {
            machine = await _dbContext.Equipment.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (machine is null)
            {
                // El filtro por tenant ya lo convirtio en invisible: la maquina es de otro gimnasio,
                // o no existe. Desde aqui las dos cosas son lo mismo a proposito.
                return NotFound();
            }
        }

        if (code is not null)
        {
            // Se comprueba contra la base y no solo con el indice unico para poder devolver un
            // mensaje que diga que maquina ya tiene ese codigo. El indice sigue siendo la garantia
            // real si dos personas guardan a la vez.
            var takenBy = await _dbContext.Equipment
                .AsNoTracking()
                .Where(e => e.InternalCode == code)
                .Select(e => new { e.Id, e.Name })
                .SingleOrDefaultAsync(cancellationToken);

            if (takenBy is not null && takenBy.Id != machine?.Id)
            {
                return Conflict($"El codigo {code} ya lo usa la maquina \"{takenBy.Name}\".");
            }
        }

        if (machine is null)
        {
            machine = new Equipment
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantProvider.CurrentTenantId,
                Name = name
            };
            _dbContext.Equipment.Add(machine);
        }

        machine.Name = name;
        machine.InternalCode = code;
        machine.Category = Trimmed(request.Category);
        machine.Zone = Trimmed(request.Zone);
        machine.Units = units;
        machine.Status = status;
        machine.NextMaintenance = request.NextMaintenance;
        // Guardar una maquina dada de baja la reactiva: es la unica forma de deshacer una baja, y
        // hacerlo asi evita un endpoint mas solo para eso.
        machine.IsActive = true;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var exerciseCount = await _dbContext.ExerciseMachines
            .CountAsync(em => em.MachineId == machine.Id, cancellationToken);

        return Ok(ToDto(machine, exerciseCount));
    }

    /// <summary>
    /// El cambio de estado de HU-14. Va aparte del guardado completo porque es la accion que hace
    /// recepcion cuando algo se averia, sin tener delante el resto de la ficha.
    /// </summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = "GymAdmin")]
    public async Task<ActionResult<MachineDto>> UpdateStatus(
        Guid id,
        UpdateMachineStatusRequest request,
        CancellationToken cancellationToken)
    {
        var status = MachineRules.NormalizeStatus(request.Status);
        if (status is null)
        {
            return BadRequest($"El estado debe ser uno de: {string.Join(", ", MachineRules.Statuses)}.");
        }

        var machine = await _dbContext.Equipment.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (machine is null)
        {
            return NotFound();
        }

        machine.Status = status;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var exerciseCount = await _dbContext.ExerciseMachines
            .CountAsync(em => em.MachineId == id, cancellationToken);

        return Ok(ToDto(machine, exerciseCount));
    }

    /// <summary>
    /// Baja logica. Nunca fisica: la maquina puede estar asociada a media biblioteca, y la FK de
    /// ExerciseMachines es Restrict, asi que un DELETE de verdad fallaria con un 500 en cuanto
    /// alguien la hubiera usado en un ejercicio.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "GymAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var machine = await _dbContext.Equipment.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (machine is null)
        {
            return NotFound();
        }

        machine.IsActive = false;
        machine.Status = MachineRules.OutOfService;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static MachineDto ToDto(Equipment machine, int exerciseCount) => new(
        machine.Id,
        machine.Name,
        machine.InternalCode,
        machine.Category,
        machine.Zone,
        machine.Units,
        machine.Status,
        machine.IsActive,
        MachineRules.IsUsable(machine.Status) && machine.IsActive,
        machine.NextMaintenance,
        exerciseCount);
}
