namespace TaskBoard.Api.Dtos;

public class TimeEntryDto
{
    public int Id { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? StoppedAt { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Note { get; set; }
    public TaskBoard.Api.Models.EntrySource Source { get; set; }
}