namespace TaskBoard.Api.Models;

public enum BlockKind { Study, Gym, Habit, Break, Other }

public enum BlockStatus { Pending, InProgress, Done, Skipped }

/// <summary>El plan de un día: la nota y sus bloques.</summary>
public class DayPlan
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public DateOnly Date { get; set; }
    public string? Note { get; set; }
    public ItemSource CreatedBy { get; set; } = ItemSource.App;
    public List<DayBlock> Blocks { get; set; } = new();
}

public class DayBlock
{
    public int Id { get; set; }
    public int DayPlanId { get; set; }
    public DayPlan? DayPlan { get; set; }

    /// <summary>Horas de Madrid.</summary>
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string Title { get; set; } = string.Empty;
    public BlockKind Kind { get; set; } = BlockKind.Other;
    public int? AreaId { get; set; }
    public int? TaskItemId { get; set; }
    public int? RoutineId { get; set; }
    public int? HabitId { get; set; }
    public int PlannedMinutes { get; set; }
    public BlockStatus Status { get; set; } = BlockStatus.Pending;
    public string? Details { get; set; }
}
