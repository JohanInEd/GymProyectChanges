using GymSaaS.Domain.Common;

namespace GymSaaS.Domain.Entities;

/// <summary>
/// El plan de alimentacion que un entrenador le asigna a un socio (especificacion 4.5,
/// <c>planes_alimentacion</c>): que desayuna, que almuerza y que cena los dias marcados.
/// <para>
/// Es una tabla propia y no un campo mas de <see cref="Routine"/> aunque las dos se asignen desde la
/// misma pantalla y con el mismo calendario. Una dieta y un entrenamiento no van del brazo: se comen
/// los dias que no se entrena, se cambian por separado y se retiran por separado. Metidas en la misma
/// fila, quitar la rutina se llevaria la dieta por delante, y una dieta para los siete dias con
/// entrenamiento tres obligaria a inventarse cuatro rutinas vacias.
/// </para>
/// <para>
/// Los tres textos son libres a proposito. Un plan de alimentacion de verdad —  alimentos, cantidades,
/// calorias, sustituciones —  es un dominio entero, y ninguna estructura que se invente aqui sin
/// pedirsela a un nutricionista seria mejor que lo que el entrenador escribe hoy en un papel.
/// </para>
/// </summary>
public sealed class MealPlan : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid MemberId { get; set; }

    /// <summary>El <see cref="User"/> con rol Trainer al que se le atribuye, igual que en la rutina.</summary>
    public Guid? TrainerId { get; set; }

    public required string Name { get; set; }

    /// <summary>
    /// Los dias exactos a los que aplica, en orden. <see cref="StartDate"/> y <see cref="EndDate"/> son
    /// el primero y el ultimo: entre medias puede haber dias que no son de este plan.
    /// </summary>
    public List<DateOnly> Days { get; set; } = new();

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// Las tres comidas. Cada una puede ir vacia —  hay planes que solo dicen que cenar —  pero no las
    /// tres a la vez: eso no seria un plan, seria una fila en blanco en el telefono del socio.
    /// </summary>
    public string? Breakfast { get; set; }
    public string? Lunch { get; set; }
    public string? Dinner { get; set; }

    public string? Notes { get; set; }

    /// <summary>Quien lo creo, por nombre, igual que <see cref="Routine.CreatedBy"/>.</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Borrado logico, como en el resto del proyecto: el historial del socio no se destruye.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Member? Member { get; set; }
}
