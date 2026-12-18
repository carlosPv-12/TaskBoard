using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class SessionExerciseDto
{
    public int Id { get; set; }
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

    /// <summary>Doble progresión: solo mientras el ejercicio no tiene series.</summary>
    public decimal? SuggestedWeight { get; set; }
    public int? SuggestedReps { get; set; }
    public string? SuggestionReason { get; set; }
    public LoadMode LoadMode { get; set; }
    public decimal? BodyweightFactor { get; set; }
    public bool IsUnilateral { get; set; }
    public ExerciseStatus Status { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<WorkoutSetDto> Sets { get; set; } = new();
}
