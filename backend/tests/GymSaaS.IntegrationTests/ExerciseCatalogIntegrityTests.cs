using GymSaaS.Domain.Common;
using GymSaaS.Domain.Enums;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// El catalogo se escribe a mano en <see cref="ExercisePresets"/> y va a seguir creciendo. Estas
/// pruebas no necesitan base: atrapan los errores de tipeo que de otro modo solo aparecerian en
/// produccion, al sembrar cada gimnasio en el arranque.
/// </summary>
public sealed class ExerciseCatalogIntegrityTests
{
    [Fact]
    public void Keys_and_names_are_unique()
    {
        // Una clave repetida rompe el indice (TenantId, CatalogKey); un nombre repetido, el de (TenantId, Name).
        Assert.Equal(ExercisePresets.All.Count, ExercisePresets.All.Select(p => p.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(ExercisePresets.All.Count, ExercisePresets.All.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_alternative_points_to_another_entry_of_the_catalogue()
    {
        var keys = ExercisePresets.All.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.All(ExercisePresets.All.Where(p => p.AlternativeKey is not null), preset =>
        {
            Assert.True(keys.Contains(preset.AlternativeKey!), $"{preset.Key}: el alternativo '{preset.AlternativeKey}' no existe.");
            Assert.NotEqual(preset.Key, preset.AlternativeKey);
        });
    }

    [Fact]
    public void Every_entry_declares_what_the_form_would_accept()
    {
        Assert.All(ExercisePresets.All, preset =>
        {
            Assert.All(preset.Contraindications, zone => Assert.Contains(zone, ContraindicationRules.Zones));
            Assert.False(preset.IsModifiable && preset.Contraindications.Count == 0, $"{preset.Key}: no puede ser modificable sin contraindicaciones.");
            Assert.NotEmpty(preset.PrimaryMuscles);
            // El formulario quita de los secundarios lo que ya es primario; si el catalogo los repitiera,
            // guardar la ficha sin tocarla cambiaria su contenido y la cortaria de las actualizaciones.
            Assert.Empty(preset.PrimaryMuscles.Intersect(preset.SecondaryMuscles));
            Assert.Equal(preset.PrimaryMuscles.Count, preset.PrimaryMuscles.Distinct().Count());
            Assert.Equal(preset.SecondaryMuscles.Count, preset.SecondaryMuscles.Distinct().Count());
            Assert.DoesNotContain(preset.PrimaryMuscleGroup, preset.SecondaryMuscleGroups);
            Assert.False(string.IsNullOrWhiteSpace(preset.Instructions), preset.Key);
            Assert.False(string.IsNullOrWhiteSpace(preset.CommonMistakes), preset.Key);
        });
    }

    [Fact]
    public void An_isolation_exercise_is_never_marked_compound()
    {
        Assert.All(
            ExercisePresets.All.Where(p => p.MovementPattern == MovementPattern.Aislamiento),
            preset => Assert.False(preset.IsCompound, preset.Key));
    }
}
