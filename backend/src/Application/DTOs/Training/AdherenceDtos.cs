namespace GymSaaS.Application.DTOs.Training;

/// <summary>
/// Como va un socio con lo que se le mando, en una ventana de dias. Es la respuesta a la unica
/// pregunta que un gimnasio hace sobre este producto: "?la estan siguiendo?".
/// </summary>
public sealed record MemberAdherenceDto(
    Guid MemberId,
    string MemberName,
    Guid? TrainerId,
    string? TrainerName,
    DateOnly From,
    DateOnly To,
    // Las series que suman los dias de rutina que caen dentro de la ventana, y las que el socio marco.
    int AssignedSets,
    int CompletedSets,
    // Recortado a 100. Los brutos van al lado sin recortar porque se puede superar lo asignado: marcar
    // no exige que el ejercicio tocara hoy (ver ClientController.MarkWorkoutSets), asi que un socio que
    // entrena de noche puede dejar series en el dia siguiente del servidor.
    int AdherencePercent,
    // Dias con rutina y dias en los que de verdad marco algo. Es lo que distingue "va al 50% porque
    // hace la mitad de cada sesion" de "va al 50% porque viene la mitad de los dias", que para un
    // entrenador son dos problemas distintos.
    int AssignedDays,
    int TrainedDays,
    DateOnly? LastWorkoutDate,
    // Null si nunca ha marcado nada en la ventana. Es la columna con la que se ordena "quien se esta
    // cayendo", que es para lo que se abre esta pantalla.
    int? DaysSinceLastWorkout);
