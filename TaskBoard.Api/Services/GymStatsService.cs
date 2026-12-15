using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Estadísticas del gimnasio. Todo se calcula aquí, no en Angular.</summary>
public static class GymStatsService
{
    public const int WeeklyTarget = 5;
    public const int BandMin = 10;
    public const int BandMax = 20;

    // ── Resumen ─────────────────────────────────────────
    public static async Task<OverviewStatsDto> OverviewAsync(AppDbContext context, int userId, int weeks, DateOnly today)
    {
        weeks = Math.Clamp(weeks, 1, 52);
        var thisWeek = GymMath.WeekStart(today);
        var firstWeek = thisWeek.AddDays(-7 * (weeks - 1));
        var yearAgo = today.AddDays(-364);

        var sessions = await context.WorkoutSessions
            .Where(s => s.UserId == userId && s.Status == SessionStatus.Finished && s.Date >= yearAgo)
            .Select(s => new { s.Date, s.DurationMinutes })
            .ToListAsync();

        var history = await SetHistory.LoadAsync(context, userId);

        var result = new OverviewStatsDto { WeeklyTarget = WeeklyTarget };

        for (var week = firstWeek; week <= thisWeek; week = week.AddDays(7))
        {
            var end = week.AddDays(7);
            result.Weeks.Add(new WeekStatDto
            {
                WeekStart = week,
                Sessions = sessions.Count(s => s.Date >= week && s.Date < end),
                VolumeKg = Math.Round(history.Where(h => h.Date >= week && h.Date < end).Sum(h => h.Volume), 1)
            });
        }

        result.StreakWeeks = Streak(sessions.Select(s => s.Date), thisWeek);

        var durations = sessions.Where(s => s.Date >= firstWeek && s.DurationMinutes is > 0).ToList();
        result.AverageDurationMinutes = durations.Count == 0
            ? null
            : Math.Round(durations.Average(s => s.DurationMinutes!.Value), 0);

        result.Heatmap = sessions
            .GroupBy(s => s.Date)
            .Select(g => new HeatDayDto { Date = g.Key, Sessions = g.Count() })
            .OrderBy(d => d.Date)
            .ToList();

        result.RecentRecords = RecentRecords(history, today);

        return result;
    }

    /// <summary>Semanas seguidas con al menos WeeklyTarget entrenos. La semana en curso solo suma si ya llega.</summary>
    public static int Streak(IEnumerable<DateOnly> sessionDates, DateOnly currentWeekStart)
    {
        var perWeek = sessionDates.GroupBy(GymMath.WeekStart).ToDictionary(g => g.Key, g => g.Count());

        var streak = 0;
        var week = currentWeekStart;

        // La semana actual aún puede completarse: si no llega, se empieza a contar desde la anterior
        if (perWeek.GetValueOrDefault(week) < WeeklyTarget) week = week.AddDays(-7);

        while (perWeek.GetValueOrDefault(week) >= WeeklyTarget)
        {
            streak++;
            week = week.AddDays(-7);
        }

        return streak;
    }

    private static List<RecentRecordDto> RecentRecords(List<SetRecord> history, DateOnly today)
    {
        var limit = today.AddDays(-30);
        var records = new List<RecentRecordDto>();

        foreach (var byExercise in history.Where(h => h.OneRepMax is not null).GroupBy(h => h.ExerciseId))
        {
            var before = byExercise.Where(h => h.Date < limit).Select(h => h.OneRepMax!.Value).DefaultIfEmpty(0).Max();
            var best = byExercise.Where(h => h.Date >= limit).OrderByDescending(h => h.OneRepMax).FirstOrDefault();

            if (best is not null && before > 0 && best.OneRepMax > before)
            {
                records.Add(new RecentRecordDto
                {
                    ExerciseId = best.ExerciseId, ExerciseName = best.ExerciseName,
                    OneRepMaxKg = best.OneRepMax!.Value, PreviousKg = before, Date = best.Date
                });
            }
        }

        return records.OrderByDescending(r => r.Date).ToList();
    }

    // ── Ejercicio ───────────────────────────────────────
    public static async Task<ExerciseStatsDto?> ExerciseAsync(AppDbContext context, int userId, int exerciseId)
    {
        var exercise = await context.Exercises.FirstOrDefaultAsync(e => e.Id == exerciseId && e.UserId == userId);
        if (exercise is null) return null;

        var result = new ExerciseStatsDto
        {
            ExerciseId = exercise.Id, Name = exercise.Name, Type = exercise.Type, LoadMode = exercise.LoadMode
        };

        if (exercise.Type == ExerciseType.Time) return result; // las de tiempo usan el progreso clásico

        var timeline = await BodyWeightTimeline.ForUserAsync(context, userId);
        var sets = (await SetHistory.LoadAsync(context, userId)).Where(s => s.ExerciseId == exerciseId).ToList();

        result.NeedsBodyWeight = exercise.LoadMode == LoadMode.Bodyweight && timeline.On(DateOnly.FromDateTime(DateTime.UtcNow)) is null;
        result.RepsMode = exercise.LoadMode == LoadMode.RepsOnly || result.NeedsBodyWeight;

        result.Points = sets
            .GroupBy(s => s.Date)
            .Select(g => new ExercisePointDto
            {
                Date = g.Key,
                OneRepMaxKg = g.Max(s => s.OneRepMax),
                BestLoadKg = g.Max(s => s.Load),
                TotalReps = g.Sum(s => s.Reps ?? 0),
                MaxReps = g.Max(s => s.Reps ?? 0),
                VolumeKg = Math.Round(g.Sum(s => s.Volume), 1)
            })
            .OrderBy(p => p.Date)
            .ToList();

        // Tabla de récords: la carga más alta con al menos N repeticiones
        foreach (var reps in new[] { 1, 3, 5, 8, 10 })
        {
            var best = sets
                .Where(s => s.Reps >= reps && s.Load is > 0)
                .OrderByDescending(s => s.Load).ThenBy(s => s.Date)
                .FirstOrDefault();
            if (best is not null)
                result.Records.Add(new RepRecordDto { Reps = reps, LoadKg = best.Load!.Value, Date = best.Date });
        }

        result.History = sets
            .GroupBy(s => new { s.SessionId, s.Date })
            .OrderByDescending(g => g.Key.Date).ThenByDescending(g => g.Key.SessionId)
            .Take(30)
            .Select(g => new ExerciseSessionDto
            {
                SessionId = g.Key.SessionId, Date = g.Key.Date,
                Sets = g.Select(s => new ExerciseSetDto { Weight = s.Weight, LoadKg = s.Load, Reps = s.Reps }).ToList()
            })
            .ToList();

        // Peso sugerido: la última sesión y el objetivo más reciente de ese ejercicio
        var lastSession = result.History.FirstOrDefault();
        if (lastSession is not null)
        {
            var target = await context.SessionExercises
                .Where(se => se.ExerciseId == exerciseId && se.WorkoutSession!.UserId == userId && se.TargetRepsMax != null)
                .OrderByDescending(se => se.WorkoutSession!.Date).ThenByDescending(se => se.Id)
                .Select(se => new { se.TargetSets, se.TargetRepsMin, se.TargetRepsMax })
                .FirstOrDefaultAsync();

            var suggestion = ProgressionAdvisor.Suggest(
                exercise, target?.TargetSets, target?.TargetRepsMin, target?.TargetRepsMax,
                lastSession.Sets.Select(s => (s.Weight, s.Reps)).ToList());

            result.SuggestedWeight = suggestion?.Weight;
            result.SuggestedReps = suggestion?.Reps;
            result.SuggestionReason = suggestion?.Reason;
        }

        return result;
    }

    // ── Músculos ────────────────────────────────────────
    public static async Task<MuscleStatsDto> MusclesAsync(AppDbContext context, int userId, int weeks, DateOnly today)
    {
        weeks = Math.Clamp(weeks, 1, 26);
        var thisWeek = GymMath.WeekStart(today);
        var firstWeek = thisWeek.AddDays(-7 * (weeks - 1));

        var rows = await context.SessionExercises
            .Where(se => se.WorkoutSession!.UserId == userId
                && se.WorkoutSession.Status == SessionStatus.Finished
                && se.WorkoutSession.Date >= firstWeek)
            .Select(se => new
            {
                se.WorkoutSession!.Date,
                se.Exercise!.MuscleGroup,
                se.Exercise.SecondaryMuscleGroups,
                Count = se.Sets.Count
            })
            .ToListAsync();

        return BuildMuscles(rows.Select(r => (r.Date, r.MuscleGroup, r.SecondaryMuscleGroups, r.Count)), firstWeek, thisWeek);
    }

    public static MuscleStatsDto BuildMuscles(
        IEnumerable<(DateOnly Date, string Muscle, string Secondary, int Sets)> rows, DateOnly firstWeek, DateOnly thisWeek)
    {
        var weeks = new List<DateOnly>();
        for (var w = firstWeek; w <= thisWeek; w = w.AddDays(7)) weeks.Add(w);

        // músculo → semana → series (principal 1, secundario 0,5)
        var table = new Dictionary<string, Dictionary<DateOnly, decimal>>();
        void Add(string muscle, DateOnly date, decimal amount)
        {
            var week = GymMath.WeekStart(date);
            if (!table.TryGetValue(muscle, out var perWeek)) table[muscle] = perWeek = new();
            perWeek[week] = perWeek.GetValueOrDefault(week) + amount;
        }

        foreach (var (date, muscle, secondary, sets) in rows)
        {
            if (sets == 0) continue;
            Add(muscle, date, sets);
            foreach (var other in secondary.Split(',', StringSplitOptions.RemoveEmptyEntries))
                Add(other, date, sets * 0.5m);
        }

        // La semana en curso está a medias: se juzga la última completa (o la actual si solo hay una)
        var judged = weeks.Count > 1 ? weeks[^2] : weeks[0];

        var result = new MuscleStatsDto { BandMin = BandMin, BandMax = BandMax, Weeks = weeks };
        foreach (var (muscle, perWeek) in table.OrderBy(kv => kv.Key))
        {
            var last = perWeek.GetValueOrDefault(judged);
            result.Muscles.Add(new MuscleWeeklyDto
            {
                Muscle = muscle,
                Sets = weeks.Select(w => perWeek.GetValueOrDefault(w)).ToList(),
                LastWeekSets = last,
                Status = last < BandMin ? "low" : last > BandMax ? "high" : "ok"
            });
        }

        var byGroup = new Dictionary<string, decimal>();
        foreach (var (muscle, perWeek) in table)
            byGroup[Group(muscle)] = byGroup.GetValueOrDefault(Group(muscle)) + perWeek.Values.Sum();

        var total = byGroup.Values.Sum();
        foreach (var name in new[] { "Empuje", "Tirón", "Pierna", "Otros" })
        {
            var sets = byGroup.GetValueOrDefault(name);
            if (sets == 0 && name == "Otros") continue;
            result.Split.Add(new SplitShareDto
            {
                Name = name, Sets = sets, Percent = total == 0 ? 0 : Math.Round(sets / total * 100, 0)
            });
        }

        return result;
    }

    private static string Group(string muscle) => muscle switch
    {
        "Pecho" or "Hombros" or "Tríceps" => "Empuje",
        "Espalda" or "Bíceps" => "Tirón",
        "Piernas" or "Glúteos" or "Isquios" => "Pierna",
        _ => "Otros"
    };

    // ── Cuerpo ──────────────────────────────────────────
    private record LiftDefinition(string Lift, string[] Keywords, decimal[] Thresholds);

    // Ratios 1RM ÷ peso corporal que marcan cada nivel (hombres, aproximados; para mujeres se escalan)
    private static readonly string[] LevelNames = ["Principiante", "Novato", "Intermedio", "Avanzado", "Élite"];
    private const decimal FemaleScale = 0.7m;

    private static readonly LiftDefinition[] Lifts =
    [
        new("Press banca", ["press banca"], [0.5m, 0.75m, 1.25m, 1.75m, 2.0m]),
        new("Sentadilla", ["sentadilla"], [0.75m, 1.25m, 1.75m, 2.25m, 2.75m]),
        new("Peso muerto rumano", ["peso muerto rumano"], [0.85m, 1.25m, 1.7m, 2.1m, 2.55m]),
        new("Press militar", ["press militar"], [0.35m, 0.55m, 0.8m, 1.1m, 1.4m]),
        new("Dominadas", ["dominada"], [1.0m, 1.2m, 1.4m, 1.65m, 1.9m])
    ];

    public static async Task<BodyStatsDto> BodyAsync(AppDbContext context, int userId, DateOnly today)
    {
        var profile = await context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        var measurements = await context.BodyMeasurements.Where(m => m.UserId == userId).ToListAsync();
        var summary = BodySummaryBuilder.Build(profile, measurements, today);

        var exercises = await context.Exercises.Where(e => e.UserId == userId).ToListAsync();
        var history = await SetHistory.LoadAsync(context, userId);
        var timeline = await BodyWeightTimeline.ForUserAsync(context, userId);
        var since = today.AddDays(-90);

        var result = new BodyStatsDto { Summary = summary };

        foreach (var lift in Lifts)
        {
            var matching = exercises
                .Where(e => lift.Keywords.Any(k => ExerciseClassifier.Normalize(e.Name).Contains(k)))
                .Select(e => e.Id)
                .ToHashSet();

            var item = new RelativeStrengthDto { Lift = lift.Lift };

            // El mejor cociente de los últimos 90 días (cada serie se compara con el peso de su día)
            var best = history
                .Where(h => matching.Contains(h.ExerciseId) && h.Date >= since && h.OneRepMax is not null)
                .Select(h => new { Set = h, BodyWeight = timeline.On(h.Date) })
                .Where(x => x.BodyWeight is > 0)
                .OrderByDescending(x => x.Set.OneRepMax / x.BodyWeight)
                .FirstOrDefault();

            if (best is not null)
            {
                item.ExerciseId = best.Set.ExerciseId;
                item.ExerciseName = best.Set.ExerciseName;
                item.OneRepMaxKg = best.Set.OneRepMax;
                item.BodyWeightKg = best.BodyWeight;
                item.Ratio = Math.Round(best.Set.OneRepMax!.Value / best.BodyWeight!.Value, 2);

                var scale = profile?.Sex == Sex.Female ? FemaleScale : 1m;
                var reached = lift.Thresholds.Count(t => item.Ratio >= t * scale);
                item.Level = reached == 0 ? "Aún sin nivel" : LevelNames[reached - 1];
                if (reached < lift.Thresholds.Length)
                {
                    item.NextLevel = LevelNames[reached];
                    item.NextLevelRatio = Math.Round(lift.Thresholds[reached] * scale, 2);
                }
            }

            result.Lifts.Add(item);
        }

        return result;
    }
}
