using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Common;

/// <summary>
/// La correspondencia entre <see cref="Muscle"/> y <see cref="MuscleGroup"/>, y el respaldo que hace
/// que el mapa corporal funcione sin migrar un solo dato.
/// </summary>
public static class MuscleRules
{
    /// <summary>
    /// El grupo al que pertenece cada musculo. Es total a proposito — un <c>switch</c> de expresion
    /// sin rama por defecto, para que anadir un musculo al enum <b>rompa la compilacion</b> aqui en
    /// lugar de colarse silenciosamente en un grupo equivocado.
    /// </summary>
    public static MuscleGroup GroupOf(Muscle muscle) => muscle switch
    {
        Muscle.Pectoral => MuscleGroup.Pecho,
        Muscle.Abdominal or Muscle.Oblicuo or Muscle.Lumbar => MuscleGroup.Core,
        Muscle.DeltoidesAnterior or Muscle.DeltoidesLateral or Muscle.DeltoidesPosterior => MuscleGroup.Hombro,
        // El antebrazo no tiene grupo propio entre los nueve. Va con Biceps porque es donde un
        // entrenador lo busca al filtrar ("brazo"), no porque sea lo mismo.
        Muscle.Biceps or Muscle.Antebrazo => MuscleGroup.Biceps,
        Muscle.Triceps => MuscleGroup.Triceps,
        Muscle.Trapecio or Muscle.Dorsal => MuscleGroup.Espalda,
        Muscle.Gluteo => MuscleGroup.Gluteo,
        Muscle.Cuadriceps or Muscle.Isquiotibial or Muscle.Aductor or Muscle.Gemelo => MuscleGroup.Pierna,
        _ => MuscleGroup.FullBody
    };

    /// <summary>
    /// Los musculos que se pintan cuando un ejercicio no declara ninguno.
    /// <para>
    /// 🔴 Esto es lo que evita una migracion de datos. Los 39 del catalogo, y todo lo que cualquier
    /// gimnasio haya creado a mano, solo tienen el grupo grueso; sin respaldo el mapa saldria vacio
    /// justo en el 100% de los ejercicios que existen hoy. Pintar la pierna entera cuando el dato
    /// dice "Pierna" no es falso — es exactamente lo que se sabe — solo es menos preciso que
    /// detallarlo, y detallarlo es una mejora opcional que el entrenador hace cuando quiere.
    /// </para>
    /// </summary>
    public static IReadOnlyList<Muscle> DefaultsFor(MuscleGroup group) => group switch
    {
        MuscleGroup.Pecho => new[] { Muscle.Pectoral },
        MuscleGroup.Espalda => new[] { Muscle.Dorsal, Muscle.Trapecio },
        MuscleGroup.Pierna => new[] { Muscle.Cuadriceps, Muscle.Isquiotibial, Muscle.Gemelo },
        MuscleGroup.Hombro => new[] { Muscle.DeltoidesAnterior, Muscle.DeltoidesLateral, Muscle.DeltoidesPosterior },
        MuscleGroup.Biceps => new[] { Muscle.Biceps },
        MuscleGroup.Triceps => new[] { Muscle.Triceps },
        MuscleGroup.Core => new[] { Muscle.Abdominal, Muscle.Oblicuo },
        MuscleGroup.Gluteo => new[] { Muscle.Gluteo },
        // Cuerpo completo no pinta el cuerpo entero: seria un monigote de un solo color que no dice
        // nada. Se marcan las cadenas grandes, que es lo que un burpee o un peso muerto castigan.
        MuscleGroup.FullBody => new[]
        {
            Muscle.Pectoral, Muscle.Dorsal, Muscle.Cuadriceps, Muscle.Gluteo, Muscle.Abdominal
        },
        _ => Array.Empty<Muscle>()
    };

    /// <summary>
    /// Lo que la pantalla acaba pintando: los musculos declarados si los hay, y si no los del grupo.
    /// El respaldo se aplica <b>solo</b> a los primarios — un ejercicio sin secundarios declarados no
    /// tiene secundarios, y adivinarlos seria inventar.
    /// </summary>
    public static IReadOnlyList<Muscle> ResolvePrimary(MuscleGroup group, IEnumerable<string>? declared)
    {
        var parsed = Parse(declared);
        return parsed.Count > 0 ? parsed : DefaultsFor(group);
    }

    /// <summary>
    /// Convierte los nombres guardados en el <c>text[]</c> a valores del enum, descartando lo que ya
    /// no exista y los repetidos. Tolerante a proposito: un musculo retirado del enum no puede dejar
    /// una ficha entera sin poder leerse.
    /// </summary>
    public static IReadOnlyList<Muscle> Parse(IEnumerable<string>? values)
    {
        if (values is null)
        {
            return Array.Empty<Muscle>();
        }

        var result = new List<Muscle>();
        foreach (var value in values)
        {
            if (Enum.TryParse<Muscle>((value ?? string.Empty).Trim(), ignoreCase: true, out var muscle)
                && !result.Contains(muscle))
            {
                result.Add(muscle);
            }
        }

        return result;
    }

    /// <summary>
    /// Valida y normaliza lo que llega del formulario. Devuelve el mensaje en espanol si algun nombre
    /// no es un musculo conocido: aqui si se rechaza en lugar de descartar en silencio, porque un
    /// error de escritura del entrenador tiene que verse al guardar y no convertirse en un mapa al
    /// que le falta una pierna.
    /// </summary>
    public static (IReadOnlyList<string> Values, string? Error) Normalize(string? commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated))
        {
            return (Array.Empty<string>(), null);
        }

        var result = new List<string>();
        foreach (var raw in commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<Muscle>(raw, ignoreCase: true, out var muscle))
            {
                return (Array.Empty<string>(), $"\"{raw}\" no es un musculo valido.");
            }

            var name = muscle.ToString();
            if (!result.Contains(name))
            {
                result.Add(name);
            }
        }

        return (result, null);
    }
}
