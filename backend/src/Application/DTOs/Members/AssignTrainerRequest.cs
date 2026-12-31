namespace GymSaaS.Application.DTOs.Members;

/// <summary>
/// Asigna (o quita) un entrenador a varios socios de una vez.
/// <para>
/// En lote y no un socio por peticion porque la pantalla es exactamente eso: se marcan N miembros en
/// la tabla y se pulsa Asignar una sola vez. Uno por uno serian N peticiones paralelas que pueden
/// quedar a medias, dejando media seleccion asignada y la otra no.
/// </para>
/// <para>
/// <see cref="TrainerId"/> nulo es la operacion "Quitar": deja al socio sin entrenador.
/// </para>
/// </summary>
public sealed record AssignTrainerRequest(Guid? TrainerId, IReadOnlyList<Guid>? MemberIds);
