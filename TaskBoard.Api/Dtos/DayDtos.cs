using System.ComponentModel.DataAnnotations;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class DayDto
{
    public DateOnly Date { get; set; }
    /// <summary>false si nadie ha preparado ese día.</summary>
    public bool Exists { get; set; }
    public string? Note { get; set; }
    public ItemSource CreatedBy { get; set; }
    public List<BlockDto> Blocks { get; set; } = new();
}

public class BlockDto
{
    public int Id { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string Title { get; set; } = string.Empty;
    public BlockKind Kind { get; set; }
    public int? AreaId { get; set; }
    public int? TaskItemId { get; set; }
    public int? RoutineId { get; set; }
    public int? HabitId { get; set; }
    public int PlannedMinutes { get; set; }
    public BlockStatus Status { get; set; }
    public string? Details { get; set; }

    /// <summary>Tiempo cerrado apuntado en el bloque.</summary>
    public int TrackedSeconds { get; set; }
    public DateTime? ActiveStartedAt { get; set; }
}

public class SaveBlockDto
{
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }

    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public BlockKind Kind { get; set; } = BlockKind.Other;
    public int? AreaId { get; set; }
    public int? TaskItemId { get; set; }
    public int? RoutineId { get; set; }
    public int? HabitId { get; set; }
    public string? Details { get; set; }
}

public record BlockStatusDto(BlockStatus Status);

public record DayNoteDto(string? Note);
