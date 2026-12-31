namespace GymSaaS.Domain.Enums;

/// <summary>
/// Para cuanto tiempo se asigna una rutina: es la eleccion que el entrenador hace en la pantalla y de
/// ella salen las fechas del periodo (ver <see cref="Common.RoutineRules"/>).
/// <para>
/// Los nombres van en espanol y se guardan como texto, igual que los enums del ejercicio y por el
/// mismo motivo: son el vocabulario de la especificacion (8.1) y la columna se lee sola en un psql.
/// La quincena que 8.1 tambien menciona no esta: nadie la pidio, y agregar un miembro al enum es un
/// cambio de una linea mas la migracion, mientras que quitar uno que ya tiene filas no lo es.
/// </para>
/// </summary>
public enum RoutineScope
{
    Dia = 0,
    Semana = 1,
    Mes = 2
}
