using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Reglas del tiempo: un solo cronómetro, enlace al bloque, sin solapes. Comunes a REST y conector.</summary>
public class TimeService(AppDbContext context, MadridClock clock)
{
    public static readonly TimeSpan MaxManual = TimeSpan.FromHours(8);

    private record Target(int? TaskId, DayBlock? Block, int? AreaId, string Title);

    /// <summary>Arranca el cronómetro; si había otro, lo para y devuelve sus nombres.</summary>
    public async Task<(TimeEntry Entry, string Title, List<string> Stopped)> StartAsync(
        int userId, int? taskId, int? blockId, int? areaId, EntrySource source)
    {
        var target = await ResolveAsync(userId, taskId, blockId, areaId);
        var now = clock.UtcNow;

        var running = await context.TimeEntries.Where(e => e.UserId == userId && e.StoppedAt == null).ToListAsync();
        var stopped = new List<string>();
        foreach (var entry in running)
        {
            entry.StoppedAt = now;
            stopped.Add(await TitleOfAsync(entry));
        }

        var block = target.Block ?? await FindBlockAtAsync(userId, clock.Now, target.TaskId, target.AreaId);
        var created = new TimeEntry
        {
            UserId = userId,
            TaskItemId = target.TaskId,
            DayBlockId = block?.Id,
            AreaId = target.AreaId,
            StartedAt = now,
            Source = source
        };
        context.TimeEntries.Add(created);

        await MarkStartedAsync(target.TaskId, block);
        await context.SaveChangesAsync();
        return (created, block?.Title ?? target.Title, stopped);
    }

    /// <summary>Para el cronómetro en marcha (o el indicado). Devuelve null si no había.</summary>
    public async Task<(TimeEntry Entry, string Title)?> StopAsync(int userId, int? entryId = null)
    {
        var entry = await context.TimeEntries.FirstOrDefaultAsync(e =>
            e.UserId == userId && e.StoppedAt == null && (entryId == null || e.Id == entryId));
        if (entry is null) return null;

        entry.StoppedAt = clock.UtcNow;
        await context.SaveChangesAsync();
        return (entry, await TitleOfAsync(entry));
    }

    public async Task<ActiveTimerDto?> ActiveAsync(int userId)
    {
        var entry = await context.TimeEntries.AsNoTracking()
            .Include(e => e.DayBlock)
            .Where(e => e.UserId == userId && e.StoppedAt == null)
            .OrderByDescending(e => e.StartedAt)
            .FirstOrDefaultAsync();
        if (entry is null) return null;

        var closed = entry.DayBlockId is null
            ? []
            : await context.TimeEntries.AsNoTracking()
                .Where(e => e.DayBlockId == entry.DayBlockId && e.StoppedAt != null)
                .ToListAsync();

        return new ActiveTimerDto
        {
            EntryId = entry.Id,
            StartedAt = entry.StartedAt,
            Title = await TitleOfAsync(entry),
            TaskId = entry.TaskItemId,
            BlockId = entry.DayBlockId,
            BlockStatus = entry.DayBlock?.Status,
            PlannedMinutes = entry.DayBlock?.PlannedMinutes,
            ClosedSeconds = (int)closed.Sum(e => (e.StoppedAt!.Value - e.StartedAt).TotalSeconds)
        };
    }

    /// <summary>Apunta un tramo ya terminado. Las horas son de Madrid.</summary>
    public async Task<TimeEntry> RegisterAsync(int userId, RegisterTimeDto dto, EntrySource source)
    {
        var target = await ResolveAsync(userId, dto.TaskId, dto.BlockId, dto.AreaId);
        var (start, end) = await CheckRangeAsync(userId, dto.Start, dto.End, null);

        var block = target.Block ?? await FindBlockAtAsync(userId, dto.Start, target.TaskId, target.AreaId);
        var entry = new TimeEntry
        {
            UserId = userId,
            TaskItemId = target.TaskId,
            DayBlockId = block?.Id,
            AreaId = target.AreaId,
            StartedAt = start,
            StoppedAt = end,
            Source = source,
            Note = Note(dto.Note)
        };
        context.TimeEntries.Add(entry);

        await MarkStartedAsync(target.TaskId, block);
        await context.SaveChangesAsync();
        return entry;
    }

    /// <summary>Corrige las horas o la nota de un tramo terminado.</summary>
    public async Task<bool> UpdateAsync(int userId, int id, DateTime localStart, DateTime localEnd, string? note)
    {
        var entry = await context.TimeEntries.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);
        if (entry is null) return false;
        if (entry.StoppedAt is null) throw new RuleException("Para el cronómetro antes de corregirlo.");

        var (start, end) = await CheckRangeAsync(userId, localStart, localEnd, id);
        entry.StartedAt = start;
        entry.StoppedAt = end;
        entry.Note = Note(note);
        entry.Source = EntrySource.Manual;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int userId, int id)
    {
        var entry = await context.TimeEntries.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);
        if (entry is null) return false;

        context.TimeEntries.Remove(entry);
        await context.SaveChangesAsync();
        return true;
    }

    /// <summary>Segundos por área y por tarea entre dos días de Madrid, incluidos.</summary>
    public async Task<(Dictionary<int, int> ByArea, Dictionary<int, int> ByTask, int Total)> SummaryAsync(
        int userId, DateOnly from, DateOnly to)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw new RuleException("El intervalo no es válido.");

        var start = clock.ToUtc(from.ToDateTime(TimeOnly.MinValue));
        var end = clock.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var now = clock.UtcNow;

        var entries = await context.TimeEntries.AsNoTracking()
            .Where(e => e.UserId == userId && e.StartedAt < end && (e.StoppedAt == null || e.StoppedAt > start))
            .ToListAsync();

        var sliced = entries.Select(e =>
        {
            var a = e.StartedAt > start ? e.StartedAt : start;
            var stop = e.StoppedAt ?? now;
            var b = stop < end ? stop : end;
            return (e.AreaId, e.TaskItemId, Seconds: (int)Math.Max(0, (b - a).TotalSeconds));
        }).ToList();

        return (
            sliced.Where(s => s.AreaId != null).GroupBy(s => s.AreaId!.Value).ToDictionary(g => g.Key, g => g.Sum(s => s.Seconds)),
            sliced.Where(s => s.TaskItemId != null).GroupBy(s => s.TaskItemId!.Value).ToDictionary(g => g.Key, g => g.Sum(s => s.Seconds)),
            sliced.Sum(s => s.Seconds));
    }

    private async Task<Target> ResolveAsync(int userId, int? taskId, int? blockId, int? areaId)
    {
        DayBlock? block = null;
        if (blockId is { } b)
        {
            block = await context.DayBlocks.FirstOrDefaultAsync(x => x.Id == b && x.DayPlan!.UserId == userId)
                ?? throw new RuleException("Ese bloque no existe.");
            taskId ??= block.TaskItemId;
            areaId ??= block.AreaId;
        }

        TaskItem? task = null;
        if (taskId is { } t)
        {
            task = await context.Tasks.FirstOrDefaultAsync(x => x.Id == t && x.UserId == userId)
                ?? throw new RuleException("Esa tarea no existe.");
            areaId ??= task.AreaId;
        }

        Area? area = null;
        if (areaId is { } a)
        {
            area = await context.Areas.FirstOrDefaultAsync(x => x.Id == a && x.UserId == userId)
                ?? throw new RuleException("Esa área no existe.");
        }

        if (task is null && block is null && area is null) throw new RuleException("Indica una tarea, un bloque o un área.");
        return new Target(task?.Id, block, area?.Id, block?.Title ?? task?.Title ?? area!.Name);
    }

    /// <summary>El bloque de ese día que contiene la hora y es de la misma tarea o área.</summary>
    private async Task<DayBlock?> FindBlockAtAsync(int userId, DateTime local, int? taskId, int? areaId)
    {
        var date = DateOnly.FromDateTime(local);
        var time = TimeOnly.FromDateTime(local);
        var blocks = await context.DayBlocks
            .Where(b => b.DayPlan!.UserId == userId && b.DayPlan.Date == date)
            .ToListAsync();
        var current = blocks.Where(b => b.Start <= time && time < b.End).ToList();

        return current.FirstOrDefault(b => taskId != null && b.TaskItemId == taskId)
            ?? current.FirstOrDefault(b => areaId != null && b.AreaId == areaId);
    }

    /// <summary>Empezar a apuntar tiempo pone la tarea y el bloque «en curso». Nunca «hechos».</summary>
    private async Task MarkStartedAsync(int? taskId, DayBlock? block)
    {
        if (block is { Status: BlockStatus.Pending }) block.Status = BlockStatus.InProgress;
        if (taskId is null) return;

        var task = await context.Tasks.FirstAsync(t => t.Id == taskId);
        if (task.Status is TaskState.Pending or TaskState.Paused) task.SetStatus(TaskState.InProgress);
    }

    private async Task<(DateTime Start, DateTime End)> CheckRangeAsync(
        int userId, DateTime localStart, DateTime localEnd, int? ignoreId)
    {
        var start = clock.ToUtc(localStart);
        var end = clock.ToUtc(localEnd);

        if (end <= start) throw new RuleException("El final debe ser posterior al inicio.");
        if (end - start > MaxManual) throw new RuleException("Un tramo no puede pasar de 8 horas.");
        if (end > clock.UtcNow) throw new RuleException("El tramo no puede acabar en el futuro.");

        var clashes = await context.TimeEntries.AsNoTracking()
            .Where(e => e.UserId == userId && e.Id != (ignoreId ?? 0)
                && e.StartedAt < end && (e.StoppedAt == null || e.StoppedAt > start))
            .OrderBy(e => e.StartedAt)
            .Take(5)
            .ToListAsync();
        if (clashes.Count > 0)
        {
            var names = new List<string>();
            foreach (var clash in clashes)
            {
                var until = clash.StoppedAt is { } stop ? clock.ToLocal(stop).ToString("HH:mm") : "en marcha";
                names.Add($"«{await TitleOfAsync(clash)}» ({clock.ToLocal(clash.StartedAt):HH:mm}-{until})");
            }
            throw new RuleException("Se solapa con " + string.Join(", ", names) + ".");
        }

        return (start, end);
    }

    private async Task<string> TitleOfAsync(TimeEntry entry)
    {
        if (entry.DayBlockId is { } blockId)
        {
            var title = await context.DayBlocks.Where(b => b.Id == blockId).Select(b => b.Title).FirstOrDefaultAsync();
            if (title is not null) return title;
        }
        if (entry.TaskItemId is { } taskId)
            return await context.Tasks.Where(t => t.Id == taskId).Select(t => t.Title).FirstOrDefaultAsync() ?? "Tarea";
        return await context.Areas.Where(a => a.Id == entry.AreaId).Select(a => a.Name).FirstOrDefaultAsync() ?? "Tiempo";
    }

    private static string? Note(string? note)
    {
        if (note?.Length > 500) throw new RuleException("La nota no puede pasar de 500 letras.");
        return string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
