namespace GymSaaS.Domain.Enums;

/// <summary>
/// Los grupos musculares de la especificacion (4.3), en el mismo orden. Se guardan como texto en la
/// base para que la columna se lea sola en un psql y para que insertar un valor nuevo no dependa de
/// que nadie haya reordenado el enum.
/// </summary>
public enum MuscleGroup
{
    Pecho = 0,
    Espalda = 1,
    Pierna = 2,
    Hombro = 3,
    Biceps = 4,
    Triceps = 5,
    Core = 6,
    Gluteo = 7,
    FullBody = 8
}
