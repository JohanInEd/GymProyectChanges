namespace GymSaaS.Application.DTOs.Inventory;

/// <summary>
/// <c>Delta</c> suma o resta unidades sobre lo que haya en la base de datos en ese momento: es lo que
/// mandan los botones + y -, y dos ventas simultaneas descuentan las dos. <c>Stock</c> fija la cantidad
/// exacta, para un conteo fisico. Si llegan los dos manda <c>Delta</c>.
/// </summary>
public sealed record UpdateStockRequest(int? Stock, int? Delta = null);
