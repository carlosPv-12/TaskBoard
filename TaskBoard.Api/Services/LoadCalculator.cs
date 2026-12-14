using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>El ÚNICO sitio donde se decide cuántos kilos cuenta una serie.</summary>
public static class LoadCalculator
{
    /// <summary>
    /// Carga efectiva en kg. Null = la serie no tiene carga medible (solo repeticiones,
    /// o peso corporal sin ninguna medición de peso).
    /// </summary>
    public static decimal? EffectiveLoad(
        LoadMode mode, bool isUnilateral, decimal? bodyweightFactor, decimal? weight, decimal? bodyWeightKg)
    {
        decimal? load = mode switch
        {
            LoadMode.External => weight ?? 0,
            // Bilateral: las dos mancuernas a la vez. Por lado: solo trabaja una.
            LoadMode.PerHand => (weight ?? 0) * (isUnilateral ? 1 : 2),
            LoadMode.Bodyweight => bodyWeightKg * (bodyweightFactor ?? 1m) + (weight ?? 0),
            _ => null
        };

        // Más asistencia que peso corporal no es una carga negativa
        return load is null ? null : Math.Max(0, Math.Round(load.Value, 2));
    }

    /// <summary>Carga × repeticiones; el doble si las repeticiones son por lado.</summary>
    public static decimal Volume(decimal? effectiveLoad, int? reps, bool isUnilateral) =>
        (effectiveLoad ?? 0) * (reps ?? 0) * (isUnilateral ? 2 : 1);

    public static decimal? EffectiveLoad(Exercise exercise, WorkoutSet set, decimal? bodyWeightKg) =>
        EffectiveLoad(exercise.LoadMode, exercise.IsUnilateral, exercise.BodyweightFactor, set.Weight, bodyWeightKg);

    public static decimal Volume(Exercise exercise, WorkoutSet set, decimal? bodyWeightKg) =>
        Volume(EffectiveLoad(exercise, set, bodyWeightKg), set.Reps, exercise.IsUnilateral);
}
