using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Los datos de cada widget de Inicio. Todo se calcula aquí.</summary>
public class HomeWidgetService(
    AppDbContext context, MadridClock clock, DayService days, TimeService time, TaskService tasks)
{
    /// <summary>Desde cuándo cuentan las horas del Plan 2027, y cuántas pide.</summary>
    public static readonly DateOnly PlanStart = new(2026, 12, 17);
    public const int PlanHours = 1320;

    public async Task<TodayWidgetDto> TodayAsync(int userId)
    {
        var areas = await AreaService.ListAsync(context, userId);
        return new(await days.GetAsync(userId, clock.Today),
            areas.Select(a => new AreaTagDto(a.Id, a.Name, a.Color)).ToList());
    }

    public async Task<TimerWidgetDto> TimerAsync(int userId)
    {
        var active = await time.ActiveAsync(userId);
        BlockDto? next = null;
        if (active is null)
        {
            var now = TimeOnly.FromDateTime(clock.Now);
            next = (await days.GetAsync(userId, clock.Today)).Blocks
                .FirstOrDefault(b => b.End > now && b.Status is BlockStatus.Pending or BlockStatus.InProgress
                    && b.Kind is not (BlockKind.Break or BlockKind.Habit));
        }

        return new(active, next);
    }

    public async Task<GymWidgetDto> GymAsync(int userId)
    {
        var today = clock.Today;
        var overview = await GymStatsService.OverviewAsync(context, userId, 1, today);
        var isoDay = ((int)today.DayOfWeek + 6) % 7 + 1;

        var routine = await context.Routines.AsNoTracking()
            .Where(r => r.UserId == userId && !r.IsArchived && r.DayOfWeek == isoDay)
            .OrderBy(r => r.Id)
            .Select(r => new RoutineTagDto(r.Id, r.Name, r.Color))
            .FirstOrDefaultAsync();
        var active = await context.WorkoutSessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == SessionStatus.InProgress)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();

        return new(routine, active, overview.StreakWeeks, overview.Weeks.Sum(w => w.Sessions), overview.WeeklyTarget,
            overview.RecentRecords.Take(3).ToList(),
            Improved(await SetHistory.LoadAsync(context, userId), today), overview.StreakUnit);
    }

    /// <summary>Ejercicios cuyo mejor 1RM estimado de los últimos 30 días supera al anterior.</summary>
    public static List<ImprovedExerciseDto> Improved(IEnumerable<SetRecord> history, DateOnly today)
    {
        var since = today.AddDays(-30);
        return history
            .Where(h => h.OneRepMax is > 0)
            .GroupBy(h => (h.ExerciseId, h.ExerciseName))
            .Select(g => new
            {
                g.Key,
                Before = g.Where(h => h.Date < since).Max(h => h.OneRepMax),
                Recent = g.Where(h => h.Date >= since).Max(h => h.OneRepMax)
            })
            .Where(x => x.Before is > 0 && x.Recent > x.Before)
            .Select(x => new ImprovedExerciseDto(x.Key.ExerciseId, x.Key.ExerciseName,
                Math.Round((x.Recent!.Value / x.Before!.Value - 1) * 100, 1)))
            .OrderByDescending(x => x.Percent)
            .Take(3)
            .ToList();
    }

    public async Task<List<HabitTodayDto>> HabitsAsync(int userId)
    {
        var today = clock.Today;
        var week = HabitProgress.StartOfWeek(today);
        var habits = await context.Habits.AsNoTracking()
            .Where(h => h.UserId == userId)
            .Include(h => h.Logs)
            .OrderBy(h => h.SortOrder).ThenBy(h => h.Id)
            .ToListAsync();

        return habits.Select(h =>
        {
            var done = h.Logs.Where(l => l.Completed).Select(l => l.Date).ToHashSet();
            var progress = HabitProgress.Calculate(
                h.TimesPerWeek, DateOnly.FromDateTime(clock.ToLocal(h.CreatedAt)), today, done);
            return new HabitTodayDto(h.Id, h.Name, done.Contains(today),
                done.Count(d => d >= week && d < week.AddDays(7)), h.TimesPerWeek,
                progress.CurrentStreak, progress.StreakUnit);
        }).ToList();
    }

    /// <summary>Tareas largas sin terminar: primero las que vencen antes.</summary>
    public async Task<List<TaskDto>> TasksAsync(int userId, int? areaId) =>
        (await tasks.ListAsync(userId))
            .Where(t => t.Kind != TaskKind.Simple && t.Status is TaskState.InProgress or TaskState.Pending
                && (areaId == null || t.AreaId == areaId))
            .OrderByDescending(t => t.Status == TaskState.InProgress)
            .ThenBy(t => t.DueDate ?? DateOnly.MaxValue)
            .Take(8)
            .ToList();

    public async Task<PlanWidgetDto> PlanAsync(int userId)
    {
        var today = clock.Today;
        var areas = await AreaService.ListAsync(context, userId);
        var study = areas.Where(a => a.Name != AreaService.PersonalName).ToList();

        var total = today < PlanStart ? [] : (await TotalByAreaAsync(userId, PlanStart, today));
        var seconds = study.Sum(a => total.GetValueOrDefault(a.Id));
        var weekStart = HabitProgress.StartOfWeek(today);
        var week = (await time.SummaryAsync(userId, weekStart, weekStart.AddDays(6))).ByArea;

        var goals = await context.Tasks.AsNoTracking()
            .Where(t => t.UserId == userId && t.Kind == TaskKind.Goal)
            .ToListAsync();
        var done = goals.Count(g => g.Status == TaskState.Done);
        var note = await context.DayPlans.AsNoTracking()
            .Where(p => p.UserId == userId && p.Date == today)
            .Select(p => p.Note)
            .FirstOrDefaultAsync();

        var hours = seconds / 3600d;
        return new(
            PlanPercent(hours, done, goals.Count),
            Math.Round(hours, 1),
            PlanHours,
            done,
            goals.Count,
            study.Where(a => a.WeeklyGoalMinutes > 0 || week.ContainsKey(a.Id))
                .Select(a => new PlanAreaDto(a.Name, a.Color, week.GetValueOrDefault(a.Id) / 60, a.WeeklyGoalMinutes))
                .ToList(),
            goals.Where(g => g.Status != TaskState.Done && g.DueDate >= today)
                .OrderBy(g => g.DueDate)
                .Take(3)
                .Select(g => new ExamDto(g.Id, g.Title, g.DueDate!.Value, g.DueDate!.Value.DayNumber - today.DayNumber))
                .ToList(),
            note);
    }

    /// <summary>% horas × 0,6 + % hitos × 0,4.</summary>
    public static int PlanPercent(double hours, int milestonesDone, int milestonesTotal)
    {
        var h = Math.Min(1, hours / PlanHours);
        var m = milestonesTotal == 0 ? 0 : (double)milestonesDone / milestonesTotal;
        return (int)Math.Round((h * 0.6 + m * 0.4) * 100);
    }

    // SummaryAsync admite como mucho un año: el plan puede durar más
    private async Task<Dictionary<int, int>> TotalByAreaAsync(int userId, DateOnly from, DateOnly to)
    {
        var result = new Dictionary<int, int>();
        for (var start = from; start <= to; start = start.AddDays(366))
        {
            var end = start.AddDays(365) < to ? start.AddDays(365) : to;
            foreach (var (area, seconds) in (await time.SummaryAsync(userId, start, end)).ByArea)
                result[area] = result.GetValueOrDefault(area) + seconds;
        }

        return result;
    }

    public async Task<BodyWidgetDto> BodyAsync(int userId)
    {
        var since = clock.Today.AddDays(-90);
        var points = await context.BodyMeasurements.AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.Date)
            .Take(60)
            .Select(m => new { m.Date, m.WeightKg })
            .ToListAsync();
        if (points.Count == 0) return new(null, null, null, []);

        points.Reverse();
        var last = points[^1];
        // La referencia es la última medida de hace 30 días o más
        var old = points.LastOrDefault(p => p.Date <= last.Date.AddDays(-30));
        return new(last.WeightKg, last.Date, old is null ? null : last.WeightKg - old.WeightKg,
            points.Where(p => p.Date >= since)
                .Select(p => new WeightPointDto { Date = p.Date, WeightKg = p.WeightKg })
                .ToList());
    }
}
