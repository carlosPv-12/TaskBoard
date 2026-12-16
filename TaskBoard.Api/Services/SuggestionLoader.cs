using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Busca el último entreno de cada ejercicio y calcula el peso sugerido.</summary>
public static class SuggestionLoader
{
    public static async Task<Dictionary<int, ProgressionSuggestion>> LoadAsync(
        AppDbContext context, int userId, DateOnly date, int currentSessionId,
        IEnumerable<SessionExercise> exercises)
    {
        var targets = exercises
            .Where(se => se.Exercise is not null && se.Sets.Count == 0)
            .ToList();
        var exerciseIds = targets.Select(se => se.ExerciseId).Distinct().ToList();
        if (exerciseIds.Count == 0) return new();

        var history = await context.SessionExercises
            .Where(se => exerciseIds.Contains(se.ExerciseId)
                && se.WorkoutSessionId != currentSessionId
                && se.WorkoutSession!.UserId == userId
                && se.WorkoutSession.Date <= date
                && se.Sets.Any())
            .OrderByDescending(se => se.WorkoutSession!.Date)
            .ThenByDescending(se => se.Id)
            .Select(se => new { se.ExerciseId, Sets = se.Sets.Select(s => new { s.Weight, s.Reps }).ToList() })
            .ToListAsync();

        var last = history.GroupBy(h => h.ExerciseId).ToDictionary(g => g.Key, g => g.First());

        var result = new Dictionary<int, ProgressionSuggestion>();
        foreach (var se in targets)
        {
            if (!last.TryGetValue(se.ExerciseId, out var previous)) continue;

            var suggestion = ProgressionAdvisor.Suggest(
                se.Exercise!, se.TargetSets, se.TargetRepsMin, se.TargetRepsMax,
                previous.Sets.Select(s => (s.Weight, s.Reps)).ToList());

            if (suggestion is not null) result[se.Id] = suggestion;
        }

        return result;
    }
}
