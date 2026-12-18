using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Resumen de un entreno: totales, récords nuevos, comparación y músculos trabajados.</summary>
public static class SessionSummaryService
{
    /// <summary>La sesión debe venir con rutinas, ejercicios, series y el ejercicio de cada uno.</summary>
    public static async Task<SessionSummaryDto> BuildAsync(AppDbContext context, WorkoutSession session)
    {
        var userId = session.UserId;
        var timeline = await BodyWeightTimeline.ForUserAsync(context, userId);
        var bodyWeight = session.BodyWeightKg ?? timeline.On(session.Date);

        var history = await SetHistory.LoadAsync(context, userId, finishedOnly: true, excludeSessionId: session.Id);

        var current = session.SessionExercises
            .Where(se => se.Exercise!.Type == ExerciseType.Strength)
            .SelectMany(se => se.Sets.Select(s => new SetRecord(
                session.Id, session.Date, se.Id, se.ExerciseId, se.Exercise!.Name, se.Exercise.MuscleGroup,
                se.Exercise.SecondaryMuscleGroups, se.Exercise.LoadMode, se.Exercise.IsUnilateral,
                s.Reps, s.Weight, LoadCalculator.EffectiveLoad(se.Exercise, s, bodyWeight))))
            .ToList();

        var allSets = session.SessionExercises.SelectMany(se => se.Sets).ToList();
        var targeted = session.SessionExercises.Where(se => se.TargetSets is not null).ToList();

        var routineNames = session.SessionRoutines
            .Where(sr => sr.Routine is not null)
            .OrderBy(sr => sr.Order)
            .Select(sr => sr.Routine!.Name)
            .ToList();

        var summary = new SessionSummaryDto
        {
            SessionId = session.Id,
            Date = session.Date,
            Name = routineNames.Count == 0 ? "Entreno libre" : string.Join(" + ", routineNames),
            DurationMinutes = session.DurationMinutes,
            SessionRpe = session.SessionRpe,
            Notes = session.Notes,
            SetsDone = allSets.Count,
            SetsTarget = targeted.Count == 0 ? null : targeted.Sum(se => se.TargetSets),
            VolumeKg = Math.Round(current.Sum(s => s.Volume), 1),
            Exercises = ExerciseProgress.Count(session.SessionExercises),
            TotalReps = allSets.Sum(s => s.Reps ?? 0),
            BodyWeightKg = bodyWeight,
            Records = Records(current, history),
            Muscles = Muscles(session)
        };

        await Compare(context, session, current, history, summary);

        return summary;
    }

    private static List<SummaryRecordDto> Records(List<SetRecord> current, List<SetRecord> history)
    {
        var records = new List<SummaryRecordDto>();

        foreach (var byExercise in current.GroupBy(s => s.ExerciseId))
        {
            var past = history.Where(h => h.ExerciseId == byExercise.Key).ToList();
            // La primera vez que haces un ejercicio no hay nada que batir
            if (past.Count == 0) continue;

            var first = byExercise.First();
            SummaryRecordDto Make(string kind, decimal value, decimal previous, decimal? atLoad = null) => new()
            {
                ExerciseId = first.ExerciseId, ExerciseName = first.ExerciseName,
                Kind = kind, Value = value, Previous = previous, AtLoadKg = atLoad
            };

            var bestOneRm = byExercise.Max(s => s.OneRepMax);
            var pastOneRm = past.Max(s => s.OneRepMax) ?? 0;
            if (bestOneRm > pastOneRm) records.Add(Make("E1rm", bestOneRm.Value, pastOneRm));

            var bestLoad = byExercise.Max(s => s.Load) ?? 0;
            var pastLoad = past.Max(s => s.Load) ?? 0;
            if (bestLoad > pastLoad && pastLoad > 0) records.Add(Make("MaxLoad", bestLoad, pastLoad));

            // Más repeticiones que nunca con una carga que ya habías usado (incluye el peso corporal sin lastre)
            if (first.Mode != LoadMode.RepsOnly)
            {
                var bestAtLoad = byExercise
                    .Where(s => s.Load is not null && s.Reps is > 0)
                    .Select(s => new
                    {
                        s.Load,
                        Reps = s.Reps!.Value,
                        Previous = past.Where(p => p.Load == s.Load && p.Reps is > 0).Select(p => p.Reps!.Value).DefaultIfEmpty(0).Max()
                    })
                    .Where(x => x.Previous > 0 && x.Reps > x.Previous)
                    .OrderByDescending(x => x.Reps - x.Previous)
                    .FirstOrDefault();

                if (bestAtLoad is not null)
                    records.Add(Make("RepsAtLoad", bestAtLoad.Reps, bestAtLoad.Previous, bestAtLoad.Load));
            }
            else
            {
                var best = byExercise.Max(s => s.Reps) ?? 0;
                var pastBest = past.Max(s => s.Reps) ?? 0;
                if (best > pastBest) records.Add(Make("MaxReps", best, pastBest));
            }
        }

        return records;
    }

    private static List<MuscleSetsDto> Muscles(WorkoutSession session)
    {
        var sets = new Dictionary<string, decimal>();

        foreach (var se in session.SessionExercises.Where(se => se.Sets.Count > 0))
        {
            Add(sets, se.Exercise!.MuscleGroup, se.Sets.Count);
            foreach (var muscle in se.Exercise.SecondaryMuscleGroups.Split(',', StringSplitOptions.RemoveEmptyEntries))
                Add(sets, muscle, se.Sets.Count * 0.5m);
        }

        return sets.OrderByDescending(kv => kv.Value).Select(kv => new MuscleSetsDto { Muscle = kv.Key, Sets = kv.Value }).ToList();
    }

    private static void Add(Dictionary<string, decimal> sets, string muscle, decimal amount) =>
        sets[muscle] = sets.GetValueOrDefault(muscle) + amount;

    /// <summary>Compara cada ejercicio con la última vez que hiciste alguna de las mismas rutinas.</summary>
    private static async Task Compare(
        AppDbContext context, WorkoutSession session, List<SetRecord> current, List<SetRecord> history,
        SessionSummaryDto summary)
    {
        var routineIds = session.SessionRoutines.Select(sr => sr.RoutineId).ToList();
        if (routineIds.Count == 0) return;

        var previous = await context.WorkoutSessions
            .Where(s => s.UserId == session.UserId && s.Id != session.Id && s.Status == SessionStatus.Finished
                && (s.Date < session.Date || (s.Date == session.Date && s.Id < session.Id))
                && s.SessionRoutines.Any(sr => routineIds.Contains(sr.RoutineId)))
            .OrderByDescending(s => s.Date).ThenByDescending(s => s.Id)
            .Select(s => new { s.Id, s.Date })
            .FirstOrDefaultAsync();

        if (previous is null) return;

        summary.ComparedWith = previous.Date.ToString("yyyy-MM-dd");
        var before = history.Where(h => h.SessionId == previous.Id).ToList();

        foreach (var byExercise in current.GroupBy(s => s.ExerciseId))
        {
            var past = before.Where(b => b.ExerciseId == byExercise.Key).ToList();
            if (past.Count == 0) continue;

            // Sin carga medible (solo repeticiones) se comparan repeticiones; si no, volumen efectivo
            var byReps = byExercise.First().Load is null;
            var now = byReps ? byExercise.Sum(s => s.Reps ?? 0) : Math.Round(byExercise.Sum(s => s.Volume), 1);
            var then = byReps ? past.Sum(s => s.Reps ?? 0) : Math.Round(past.Sum(s => s.Volume), 1);

            summary.Comparison.Add(new SummaryComparisonDto
            {
                ExerciseId = byExercise.Key,
                ExerciseName = byExercise.First().ExerciseName,
                Unit = byReps ? "reps" : "kg",
                Current = now,
                Previous = then,
                // Menos de un 1 % de diferencia no cuenta como cambio
                Direction = now > then * 1.01m ? "up" : now < then * 0.99m ? "down" : "same"
            });
        }
    }
}
