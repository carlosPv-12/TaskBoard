using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class RoutineExerciseDto
{
    public int ExerciseId { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public ExerciseType ExerciseType { get; set; }
    public int Order { get; set; }
    public int? TargetSets { get; set; }
    public int? TargetRepsMin { get; set; }
    public int? TargetRepsMax { get; set; }
    public int? TargetRir { get; set; }
    public int? TargetSeconds { get; set; }
    public int? RestSeconds { get; set; }
    public string? Notes { get; set; }
    public int? SupersetGroup { get; set; }
}
