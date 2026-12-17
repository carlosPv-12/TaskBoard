using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public record StartTimerDto(int? TaskId, int? BlockId, int? AreaId);

/// <summary>Un tramo apuntado a mano, en hora de Madrid ("2026-12-17T09:10").</summary>
public record RegisterTimeDto(int? TaskId, int? BlockId, int? AreaId, DateTime Start, DateTime End, string? Note);

public class ActiveTimerDto
{
    public int EntryId { get; set; }
    public DateTime StartedAt { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? TaskId { get; set; }
    public int? BlockId { get; set; }
    public BlockStatus? BlockStatus { get; set; }

    /// <summary>Minutos previstos del bloque; null si no va en ninguno.</summary>
    public int? PlannedMinutes { get; set; }

    /// <summary>Tiempo ya cerrado del bloque.</summary>
    public int ClosedSeconds { get; set; }
}
