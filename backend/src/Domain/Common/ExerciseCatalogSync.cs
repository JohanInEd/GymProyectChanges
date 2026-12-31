using System.Security.Cryptography;
using System.Text;
using GymSaaS.Domain.Entities;

namespace GymSaaS.Domain.Common;

/// <summary>
/// Como una ficha del catalogo (<see cref="ExercisePreset"/>) se convierte en un ejercicio de un
/// gimnasio y como se sabe despues si ese ejercicio sigue siendo la ficha tal cual o el gimnasio ya
/// lo hizo suyo.
/// <para>
/// La copia queda ligada al catalogo por <see cref="Exercise.CatalogKey"/> y guarda en
/// <see cref="Exercise.CatalogHash"/> la huella de la ficha que se le copio. Si la huella de lo que
/// el ejercicio tiene <b>hoy</b> sigue siendo esa, nadie lo edito y una ficha corregida puede
/// reemplazarlo; si no, el gimnasio lo personalizo y se respeta. Se compara contenido y no una marca
/// de "editado" a proposito: guardar el formulario sin cambiar nada (por ejemplo para subir la foto)
/// no debe cortar las actualizaciones del catalogo.
/// </para>
/// </summary>
public static class ExerciseCatalogSync
{
    /// <summary>Un ejercicio nuevo del gimnasio copiado de la ficha, ya ligado al catalogo.</summary>
    public static Exercise CreateFrom(ExercisePreset preset, Guid tenantId)
    {
        var exercise = new Exercise
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = preset.Name,
            CatalogKey = preset.Key
        };

        Apply(exercise, preset);
        return exercise;
    }

    /// <summary>
    /// Escribe la ficha sobre el ejercicio. Solo toca los campos que el catalogo trae: la imagen, las
    /// maquinas, los pasos y el alternativo son del gimnasio y no se pisan (el alternativo se propone
    /// solo cuando la copia no tiene uno, ver el sembrador).
    /// </summary>
    public static void Apply(Exercise exercise, ExercisePreset preset)
    {
        exercise.Name = preset.Name;
        exercise.PrimaryMuscleGroup = preset.PrimaryMuscleGroup;
        exercise.SecondaryMuscleGroups = preset.SecondaryMuscleGroups.Select(group => group.ToString()).ToList();
        exercise.Type = preset.Type;
        exercise.MovementPattern = preset.MovementPattern;
        exercise.MinimumLevel = preset.MinimumLevel;
        exercise.IsCompound = preset.IsCompound;
        exercise.Instructions = preset.Instructions;
        exercise.CommonMistakes = preset.CommonMistakes;
        exercise.Contraindications = preset.Contraindications.ToList();
        exercise.IsModifiable = preset.IsModifiable && preset.Contraindications.Count > 0;
        exercise.EquipmentCategory = preset.Equipment;
        exercise.PrimaryMuscles = preset.PrimaryMuscles.Select(muscle => muscle.ToString()).ToList();
        exercise.SecondaryMuscles = preset.SecondaryMuscles.Select(muscle => muscle.ToString()).ToList();
        exercise.CatalogHash = Hash(preset);
    }

    /// <summary>La huella de la ficha del catalogo.</summary>
    public static string Hash(ExercisePreset preset) => Hash(
        preset.Name,
        preset.PrimaryMuscleGroup.ToString(),
        preset.SecondaryMuscleGroups.Select(group => group.ToString()),
        preset.Type.ToString(),
        preset.MovementPattern.ToString(),
        preset.MinimumLevel.ToString(),
        preset.IsCompound,
        preset.Instructions,
        preset.CommonMistakes,
        preset.Contraindications,
        preset.Equipment.ToString(),
        preset.PrimaryMuscles.Select(muscle => muscle.ToString()),
        preset.SecondaryMuscles.Select(muscle => muscle.ToString()),
        preset.IsModifiable && preset.Contraindications.Count > 0);

    /// <summary>La huella de lo que el ejercicio tiene hoy, sobre los mismos campos que trae la ficha.</summary>
    public static string Hash(Exercise exercise) => Hash(
        exercise.Name,
        exercise.PrimaryMuscleGroup.ToString(),
        exercise.SecondaryMuscleGroups,
        exercise.Type.ToString(),
        exercise.MovementPattern.ToString(),
        exercise.MinimumLevel.ToString(),
        exercise.IsCompound,
        exercise.Instructions,
        exercise.CommonMistakes,
        exercise.Contraindications,
        exercise.EquipmentCategory.ToString(),
        exercise.PrimaryMuscles,
        exercise.SecondaryMuscles,
        exercise.IsModifiable);

    /// <summary>True si el ejercicio sigue siendo la ficha que se le copio, sin ediciones del gimnasio.</summary>
    public static bool IsUnmodified(Exercise exercise) =>
        exercise.CatalogHash is not null && exercise.CatalogHash == Hash(exercise);

    private static string Hash(
        string name,
        string primaryMuscleGroup,
        IEnumerable<string> secondaryMuscleGroups,
        string type,
        string movementPattern,
        string minimumLevel,
        bool isCompound,
        string? instructions,
        string? commonMistakes,
        IEnumerable<string> contraindications,
        string equipment,
        IEnumerable<string> primaryMuscles,
        IEnumerable<string> secondaryMuscles,
        bool isModifiable = false)
    {
        // Las listas se ordenan y el texto se recorta porque son conjuntos y el formulario los reenvia
        // en su propio orden y recortados: sin esto, abrir la ficha y guardarla sin tocar nada la
        // marcaria como personalizada.
        var canonical = string.Join('\u001f', new[]
        {
            name.Trim(),
            primaryMuscleGroup,
            string.Join(',', secondaryMuscleGroups.OrderBy(value => value, StringComparer.Ordinal)),
            type,
            movementPattern,
            minimumLevel,
            isCompound ? "1" : "0",
            (instructions ?? string.Empty).Trim(),
            (commonMistakes ?? string.Empty).Trim(),
            string.Join(',', contraindications.OrderBy(value => value, StringComparer.Ordinal)),
            equipment,
            string.Join(',', primaryMuscles.OrderBy(value => value, StringComparer.Ordinal)),
            string.Join(',', secondaryMuscles.OrderBy(value => value, StringComparer.Ordinal))
        });

        if (isModifiable)
        {
            canonical += "\u001fmodifiable";
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }
}
