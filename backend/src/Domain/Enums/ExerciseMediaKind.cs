namespace GymSaaS.Domain.Enums;

/// <summary>
/// Los dos archivos que puede tener un ejercicio. La imagen es obligatoria y la animacion opcional
/// (especificacion 4.3 y 9.1), y cada ejercicio tiene como maximo uno de cada tipo: subir una
/// segunda reemplaza la anterior.
/// </summary>
public enum ExerciseMediaKind
{
    Image = 0,
    Animation = 1
}
