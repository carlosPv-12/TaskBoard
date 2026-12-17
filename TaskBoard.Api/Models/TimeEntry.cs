namespace TaskBoard.Api.Models;

/// <summary>De dónde sale un tramo: cronómetro de la app, Claude o apuntado a mano.</summary>
public enum EntrySource { App, Claude, Manual }

public class TimeEntry
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>Al menos uno de los tres: tarea, bloque o área.</summary>
    public int? TaskItemId { get; set; }
    public TaskItem? TaskItem { get; set; }
    public int? DayBlockId { get; set; }
    public DayBlock? DayBlock { get; set; }
    public int? AreaId { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? StoppedAt { get; set; }
    public EntrySource Source { get; set; } = EntrySource.App;
    public string? Note { get; set; }
}
