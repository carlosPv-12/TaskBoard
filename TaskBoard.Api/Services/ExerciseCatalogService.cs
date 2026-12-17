using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Lo que se sabe de cada ejercicio además de sus datos: en qué rutinas está y su última marca.</summary>
public static class ExerciseCatalogService
{
    public static async Task<List<ExerciseOverviewDto>> OverviewAsync(AppDbContext context, int userId)
    {
        var ids = await context.Exercises.Where(e => e.UserId == userId).Select(e => e.Id).ToListAsync();

        var routines = (await context.RoutineExercises
                .Where(re => re.Routine!.UserId == userId && !re.Routine.IsArchived)
                .Select(re => new { re.ExerciseId, re.Routine!.Name })
                .ToListAsync())
            .ToLookup(r => r.ExerciseId, r => r.Name);

        var sets = await context.WorkoutSets
            .Where(s => s.SessionExercise!.WorkoutSession!.UserId == userId
                && s.SessionExercise.WorkoutSession.Status == SessionStatus.Finished)
            .Select(s => new
            {
                s.SessionExercise!.ExerciseId,
                s.SessionExercise.WorkoutSession!.Date,
                SessionId = s.SessionExercise.WorkoutSessionId,
                s.Weight,
                s.Reps,
                s.DurationSeconds
            })
            .ToListAsync();

        // La mejor serie del último entreno: más peso y, a igualdad, más repeticiones o más tiempo
        var last = sets
            .GroupBy(s => s.ExerciseId)
            .ToDictionary(g => g.Key, g => g
                .OrderByDescending(s => s.Date).ThenByDescending(s => s.SessionId)
                .ThenByDescending(s => s.Weight ?? 0).ThenByDescending(s => s.Reps ?? 0)
                .ThenByDescending(s => s.DurationSeconds ?? 0)
                .First());

        return ids.Select(id =>
        {
            var mark = last.GetValueOrDefault(id);
            return new ExerciseOverviewDto
            {
                ExerciseId = id,
                Routines = routines[id].Distinct().Order().ToList(),
                LastDate = mark?.Date,
                LastWeight = mark?.Weight,
                LastReps = mark?.Reps,
                LastSeconds = mark?.DurationSeconds
            };
        }).ToList();
    }
}
