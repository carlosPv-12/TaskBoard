using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

public record ProgressionSuggestion(decimal? Weight, int? Reps, string Reason);

/// <summary>Doble progresión: primero más repeticiones, y al llegar al máximo del rango, más peso.</summary>
public static class ProgressionAdvisor
{
    private static readonly HashSet<string> LegGroups = ["Piernas", "Cuádriceps", "Glúteos", "Isquios", "Gemelos"];

    public static decimal Increment(string muscleGroup) => LegGroups.Contains(muscleGroup) ? 5m : 2.5m;

    /// <summary>Null si no hay histórico o el ejercicio es de tiempo.</summary>
    public static ProgressionSuggestion? Suggest(
        Exercise exercise, int? targetSets, int? repsMin, int? repsMax,
        IReadOnlyList<(decimal? Weight, int? Reps)> lastSets)
    {
        var sets = lastSets.Where(s => s.Reps is > 0).ToList();
        if (exercise.Type == ExerciseType.Time || sets.Count == 0) return null;

        if (exercise.LoadMode == LoadMode.RepsOnly)
        {
            var next = Math.Min(sets.Min(s => s.Reps!.Value) + 1, repsMax ?? int.MaxValue);
            return new ProgressionSuggestion(null, next, "Intenta una repetición más que la última vez.");
        }

        // Las series de trabajo son las del peso más alto; las de calentamiento no cuentan
        var top = sets.Max(s => s.Weight ?? 0);
        var working = sets.Where(s => (s.Weight ?? 0) == top).ToList();
        var lowestReps = working.Min(s => s.Reps!.Value);

        var reachedMax = repsMax is not null
            && working.Count >= (targetSets ?? 1)
            && working.All(s => s.Reps >= repsMax);

        if (reachedMax)
        {
            return new ProgressionSuggestion(
                top + Increment(exercise.MuscleGroup), repsMin ?? repsMax,
                $"Llegaste a {repsMax} repeticiones en todas las series: sube el peso.");
        }

        return new ProgressionSuggestion(
            top, Math.Min(lowestReps + 1, repsMax ?? int.MaxValue),
            "Mismo peso: intenta una repetición más en cada serie.");
    }
}
