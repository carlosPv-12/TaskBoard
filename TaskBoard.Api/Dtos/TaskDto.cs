using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class TaskDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsDone { get; set; }
    public DateTime CreatedAt { get; set; }

    public TaskKind Kind { get; set; }
    public int? AreaId { get; set; }
    public int? ParentId { get; set; }
    public string? Description { get; set; }
    public string? Url { get; set; }
    public TaskState Status { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public int? TargetMinutes { get; set; }
    public ProgressMode ProgressMode { get; set; }
    public int? ProgressPercent { get; set; }
    public string? ExternalKey { get; set; }
    public ItemSource Source { get; set; }

    /// <summary>El porcentaje ya calculado, según el modo.</summary>
    public int Percent { get; set; }

    /// <summary>Tiempo cerrado, incluido el de las subtareas. El cronómetro en marcha va aparte.</summary>
    public int TrackedSeconds { get; set; }
    public int? ActiveEntryId { get; set; }
    public DateTime? ActiveStartedAt { get; set; }
    public List<TaskDto> Subtasks { get; set; } = new();
}
