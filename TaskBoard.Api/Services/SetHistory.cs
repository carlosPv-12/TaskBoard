using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Una serie de fuerza con su carga efectiva ya calculada.</summary>
public record SetRecord(
    int SessionId, DateOnly Date, int SessionExerciseId, int ExerciseId, string ExerciseName,
    string MuscleGroup, string SecondaryMuscleGroups, LoadMode Mode, bool IsUnilateral,
    int? Reps, decimal? Weight, decimal? Load)
{
    public decimal Volume => LoadCalculator.Volume(Load, Reps, IsUnilateral);
    public decimal? OneRepMax => GymMath.Epley(Load, Reps);
}

/// <summary>Todas las series de fuerza del usuario, listas para estadísticas y récords.</summary>
public static class SetHistory
{
    public static async Task<List<SetRecord>> LoadAsync(
        AppDbContext context, int userId, bool finishedOnly = true, int? excludeSessionId = null)
    {
        var rows = await context.WorkoutSets
            .Where(s => s.SessionExercise!.WorkoutSession!.UserId == userId
                && s.SessionExercise.Exercise!.Type == ExerciseType.Strength
                && (!finishedOnly || s.SessionExercise.WorkoutSession.Status == SessionStatus.Finished)
                && (excludeSessionId == null || s.SessionExercise.WorkoutSessionId != excludeSessionId))
            .Select(s => new
            {
                SessionId = s.SessionExercise!.WorkoutSessionId,
                s.SessionExercise.WorkoutSession!.Date,
                s.SessionExercise.WorkoutSession.BodyWeightKg,
                s.SessionExerciseId,
                s.SessionExercise.ExerciseId,
                s.SessionExercise.Exercise!.Name,
                s.SessionExercise.Exercise.MuscleGroup,
                s.SessionExercise.Exercise.SecondaryMuscleGroups,
                s.SessionExercise.Exercise.LoadMode,
                s.SessionExercise.Exercise.IsUnilateral,
                s.SessionExercise.Exercise.BodyweightFactor,
                s.Reps,
                s.Weight
            })
            .ToListAsync();

        var timeline = await BodyWeightTimeline.ForUserAsync(context, userId);

        return rows
            .Select(r => new SetRecord(
                r.SessionId, r.Date, r.SessionExerciseId, r.ExerciseId, r.Name, r.MuscleGroup,
                r.SecondaryMuscleGroups, r.LoadMode, r.IsUnilateral, r.Reps, r.Weight,
                LoadCalculator.EffectiveLoad(
                    r.LoadMode, r.IsUnilateral, r.BodyweightFactor, r.Weight,
                    r.BodyWeightKg ?? timeline.On(r.Date))))
            .ToList();
    }
}
