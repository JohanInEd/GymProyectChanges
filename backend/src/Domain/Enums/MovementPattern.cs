namespace GymSaaS.Domain.Enums;

/// <summary>
/// patron_movimiento de la especificacion (4.3). Todavia no lo consume nadie: es la entrada que el
/// generador asistido de rutinas necesita para repartir los patrones por sesion (7.3), y se captura
/// desde ya porque pedirlo despues obligaria a revisar a mano cada ejercicio ya creado.
/// </summary>
public enum MovementPattern
{
    EmpujeHorizontal = 0,
    EmpujeVertical = 1,
    TraccionHorizontal = 2,
    TraccionVertical = 3,
    DominanteRodilla = 4,
    DominanteCadera = 5,
    Core = 6,
    Cardio = 7,

    /// <summary>
    /// Una sola articulacion: curl, extension de triceps, elevacion lateral, curl femoral, gemelos.
    /// Antes se forzaban en el patron mas parecido (un curl figuraba como traccion vertical), y el
    /// generador habria contado un curl como si fuera un jalon al repartir la sesion. Se guarda como
    /// texto, asi que agregarlo al final no necesita migracion.
    /// </summary>
    Aislamiento = 8
}
