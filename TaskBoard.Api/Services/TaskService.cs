using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Reglas de las tareas, comunes a la API REST y al conector.</summary>
public class TaskService(AppDbContext context, MadridClock clock)
{
    /// <summary>Tareas de primer nivel, cada una con sus subtareas, su tiempo y su %.</summary>
    public async Task<List<TaskDto>> ListAsync(int userId)
    {
        var tasks = await context.Tasks
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .Include(t => t.TimeEntries)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .ToListAsync();

        var children = tasks.Where(t => t.ParentId != null).ToLookup(t => t.ParentId!.Value);
        return tasks.Where(t => t.ParentId == null).Select(t => Map(t, children[t.Id].ToList())).ToList();
    }

    public async Task<TaskDto?> GetAsync(int userId, int id) =>
        (await ListAsync(userId)).SelectMany(t => t.Subtasks.Prepend(t)).FirstOrDefault(t => t.Id == id);

    public static TaskDto Map(TaskItem task, IReadOnlyList<TaskItem> subtasks)
    {
        var mapped = subtasks.Select(s => Map(s, [])).ToList();
        var seconds = mapped.Sum(s => s.TrackedSeconds) + (int)task.TimeEntries
            .Where(e => e.StoppedAt != null)
            .Sum(e => (e.StoppedAt!.Value - e.StartedAt).TotalSeconds);
        var active = task.TimeEntries.FirstOrDefault(e => e.StoppedAt == null);

        return new TaskDto
        {
            Id = task.Id,
            Title = task.Title,
            IsDone = task.IsDone,
            CreatedAt = task.CreatedAt,
            Kind = task.Kind,
            AreaId = task.AreaId,
            ParentId = task.ParentId,
            Description = task.Description,
            Url = task.Url,
            Status = task.Status,
            StartDate = task.StartDate,
            DueDate = task.DueDate,
            TargetMinutes = task.TargetMinutes,
            ProgressMode = task.ProgressMode,
            ProgressPercent = task.ProgressPercent,
            ExternalKey = task.ExternalKey,
            Source = task.Source,
            TrackedSeconds = seconds,
            Percent = TaskProgress.Percent(task, subtasks.Count(s => s.Status == TaskState.Done), subtasks.Count, seconds),
            ActiveEntryId = active?.Id,
            ActiveStartedAt = active?.StartedAt,
            Subtasks = mapped
        };
    }

    public async Task<TaskItem> CreateAsync(int userId, CreateTaskDto dto, ItemSource source = ItemSource.App)
    {
        var task = new TaskItem { UserId = userId, CreatedAt = clock.UtcNow, Source = source };

        if (dto.ParentId is { } parentId)
        {
            var parent = await context.Tasks.FirstOrDefaultAsync(t => t.Id == parentId && t.UserId == userId)
                ?? throw new RuleException("La tarea principal no existe.");
            if (parent.ParentId != null) throw new RuleException("Una subtarea no puede tener subtareas.");
            task.ParentId = parent.Id;
            dto.AreaId = parent.AreaId;
            dto.Kind = TaskKind.Simple;
        }

        dto.ProgressMode ??= dto.TargetMinutes != null ? ProgressMode.Time
            : dto.Kind is TaskKind.Course or TaskKind.Project ? ProgressMode.Subtasks
            : ProgressMode.Manual;

        await ApplyAsync(task, dto);
        context.Tasks.Add(task);
        await context.SaveChangesAsync();
        return task;
    }

    /// <summary>Sustituye el detalle de una tarea por lo que venga.</summary>
    public async Task<bool> UpdateAsync(int userId, int id, CreateTaskDto dto)
    {
        var task = await context.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);
        if (task is null) return false;

        dto.ProgressMode ??= task.ProgressMode;
        await ApplyAsync(task, dto);
        await context.SaveChangesAsync();
        return true;
    }

    private async Task ApplyAsync(TaskItem task, CreateTaskDto dto)
    {
        if (dto.AreaId is { } areaId && !await context.Areas.AnyAsync(a => a.Id == areaId && a.UserId == task.UserId))
            throw new RuleException("Esa área no existe.");

        var subtasksFollow = task.Id != 0 && task.AreaId != dto.AreaId;

        task.Title = dto.Title.Trim();
        task.Kind = dto.Kind;
        task.AreaId = dto.AreaId;
        task.Description = Clean(dto.Description);
        task.Url = Clean(dto.Url);
        task.StartDate = dto.StartDate;
        task.DueDate = dto.DueDate;
        task.TargetMinutes = dto.TargetMinutes;
        task.ProgressMode = dto.ProgressMode!.Value;
        task.ProgressPercent = dto.ProgressPercent;
        if (dto.Status is { } status) await SetStatusAsync(task, status);

        Validate(task);

        if (subtasksFollow)
        {
            foreach (var child in await context.Tasks.Where(t => t.ParentId == task.Id).ToListAsync())
                child.AreaId = task.AreaId;
        }
    }

    /// <summary>Cambia el estado; al completar una tarea se para su cronómetro. No guarda.</summary>
    public async Task SetStatusAsync(TaskItem task, TaskState status)
    {
        task.SetStatus(status);
        if (status != TaskState.Done || task.Id == 0) return;

        foreach (var entry in await context.TimeEntries.Where(e => e.TaskItemId == task.Id && e.StoppedAt == null).ToListAsync())
            entry.StoppedAt = clock.UtcNow;
    }

    public static void Validate(TaskItem task)
    {
        if (task.Title.Length is < 3 or > 200) throw new RuleException("El título debe tener entre 3 y 200 letras.");
        if (task.Description?.Length > 2000) throw new RuleException("La descripción no puede pasar de 2.000 letras.");
        if (task.Url is { } url && (url.Length > 500
                || !Uri.TryCreate(url, UriKind.Absolute, out var parsed)
                || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)))
            throw new RuleException("El enlace debe empezar por http:// o https://.");
        if (task.ProgressPercent is < 0 or > 100) throw new RuleException("El porcentaje va de 0 a 100.");
        if (task.TargetMinutes is < 1 or > 600_000) throw new RuleException("Las horas objetivo no son válidas.");
        if (task.DueDate < task.StartDate) throw new RuleException("La fecha límite es anterior a la de inicio.");
        if (task.ExternalKey?.Length > 80) throw new RuleException("La clave no puede pasar de 80 letras.");
    }

    /// <summary>Borra la tarea y sus subtareas. El tiempo apuntado se conserva.</summary>
    public async Task<bool> DeleteAsync(int userId, int id)
    {
        var tasks = await context.Tasks.Where(t => t.UserId == userId && (t.Id == id || t.ParentId == id)).ToListAsync();
        if (tasks.All(t => t.Id != id)) return false;

        // Un cronómetro en marcha se cierra: no puede quedarse corriendo sin tarea
        var ids = tasks.Select(t => (int?)t.Id).ToList();
        foreach (var entry in await context.TimeEntries.Where(e => ids.Contains(e.TaskItemId) && e.StoppedAt == null).ToListAsync())
            entry.StoppedAt = clock.UtcNow;

        context.Tasks.RemoveRange(tasks);
        await context.SaveChangesAsync();
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
