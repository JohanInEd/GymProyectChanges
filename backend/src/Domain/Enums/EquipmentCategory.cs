namespace GymSaaS.Domain.Enums;

/// <summary>
/// Con que se hace el ejercicio, como categoria.
/// <para>
/// No sustituye a la relacion con <c>Equipment</c> y no se solapa con ella: aquella dice <b>que
/// maquina concreta de esta sala</b> se usa (con su codigo y su zona, HU-13), y esta dice <b>de que
/// tipo de material se trata</b>. Hacia falta porque la mitad del catalogo no tiene maquina ninguna
/// — una flexion o un curl con mancuerna no son una fila del inventario — y hasta ahora esos
/// ejercicios no se podian clasificar de ninguna forma.
/// </para>
/// </summary>
public enum EquipmentCategory
{
    /// <summary>El valor por defecto: los ejercicios que ya existian no declararon ninguna.</summary>
    Otro,
    PesoCorporal,
    Mancuerna,
    Barra,
    Maquina,
    Polea,
    Kettlebell,
    Banda,
    Balon,
    Cardio
}
