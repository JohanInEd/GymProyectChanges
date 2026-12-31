namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Una maquina del inventario. Es la misma fila que <c>EquipmentDto</c> de Operaciones, con los
/// campos que esa pantalla no maneja: ver la entidad Equipment para el porque de una sola tabla.
/// </summary>
public sealed record MachineDto(
    Guid Id,
    string Name,
    string? InternalCode,
    string? Category,
    string? Zone,
    int Units,
    string Status,
    // Vigente en el inventario. Distinto de Available: una maquina dada de baja no esta vigente, y
    // una en mantenimiento si lo esta pero no se puede usar. La pantalla necesita las dos.
    bool Active,
    bool Available,
    DateOnly? NextMaintenance,
    // Cuantos ejercicios de la biblioteca la usan: es lo que hace visible el efecto de ponerla en
    // mantenimiento antes de hacerlo.
    int ExerciseCount);

public sealed record SaveMachineRequest(
    Guid? Id,
    string Name,
    string? InternalCode,
    string? Category,
    string? Zone,
    int? Units,
    string? Status,
    DateOnly? NextMaintenance);

public sealed record UpdateMachineStatusRequest(string Status);
