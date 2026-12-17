namespace TaskBoard.Api.Models;

public class TaskItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Title { get; set; } = string.Empty;

    /// <summary>Se mantiene en sincronía con Status (la app 1.2 solo conoce este campo).</summary>
    public bool IsDone { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<TimeEntry> TimeEntries { get; set; } = new List<TimeEntry>();

    public TaskKind Kind { get; set; } = TaskKind.Simple;
    public int? AreaId { get; set; }
    public Area? Area { get; set; }

    /// <summary>Subtareas: un solo nivel.</summary>
    public int? ParentId { get; set; }
    public TaskItem? Parent { get; set; }

    public string? Description { get; set; }
    public string? Url { get; set; }
    public TaskState Status { get; set; } = TaskState.Pending;
    public DateOnly? StartDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public int? TargetMinutes { get; set; }
    public ProgressMode ProgressMode { get; set; } = ProgressMode.Manual;

    /// <summary>Solo en modo Manual.</summary>
    public int? ProgressPercent { get; set; }

    /// <summary>Clave estable para que Claude actualice sin duplicar. Única por usuario.</summary>
    public string? ExternalKey { get; set; }
    public ItemSource Source { get; set; } = ItemSource.App;
    public int SortOrder { get; set; }

    public void SetStatus(TaskState status)
    {
        Status = status;
        IsDone = status == TaskState.Done;
    }
}
