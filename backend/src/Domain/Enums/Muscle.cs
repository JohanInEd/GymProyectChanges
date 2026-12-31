namespace GymSaaS.Domain.Enums;

/// <summary>
/// Los musculos concretos que trabaja un ejercicio, al detalle con el que se puede <b>dibujar</b>.
/// <para>
/// Convive con <see cref="MuscleGroup"/> en lugar de sustituirlo, y no es duplicacion: el grupo es la
/// etiqueta con la que se filtra (la biblioteca, el generador de rutinas y el historial del socio
/// tienen los nueve valores cableados), y este enum es el que colorea el mapa corporal. "Pierna" no
/// se puede pintar — hay que saber si es el cuadriceps, el isquiotibial o el gemelo. Cada valor de
/// aqui pertenece a exactamente un <see cref="MuscleGroup"/>, y esa correspondencia vive en
/// <c>MuscleRules.GroupOf</c>, asi que los dos niveles nunca pueden contradecirse.
/// </para>
/// <para>
/// Se guardan como texto, igual que el resto de enums del dominio de entrenamiento: la columna se lee
/// sola en un psql y anadir un musculo no depende de que nadie haya reordenado el enum.
/// </para>
/// </summary>
public enum Muscle
{
    // Tronco, cara anterior.
    Pectoral,
    Abdominal,
    Oblicuo,

    // Hombro, separado en tres porque un press militar y un pajaro no trabajan el mismo deltoides, y
    // pintarlos igual haria el mapa inutil justo donde mas se nota.
    DeltoidesAnterior,
    DeltoidesLateral,
    DeltoidesPosterior,

    // Brazo.
    Biceps,
    Triceps,
    Antebrazo,

    // Tronco, cara posterior.
    Trapecio,
    Dorsal,
    Lumbar,

    // Tren inferior.
    Gluteo,
    Cuadriceps,
    Isquiotibial,
    Aductor,
    Gemelo
}
