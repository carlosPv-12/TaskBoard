namespace TaskBoard.Api.Models;

public class SessionExercise
{
    public int Id { get; set; }
    public int WorkoutSessionId { get; set; }
    public WorkoutSession? WorkoutSession { get; set; }
    public int ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }
    public int Order { get; set; }

    // Copia del objetivo de la rutina al empezar: el historial conserva lo que tocaba ese día
    public int? TargetSets { get; set; }
    public int? TargetRepsMin { get; set; }
    public int? TargetRepsMax { get; set; }
    public int? TargetRir { get; set; }
    public int? TargetSeconds { get; set; }
    public int? RestSeconds { get; set; }
    public string? Notes { get; set; }
    public int? SupersetGroup { get; set; }

    public ExerciseStatus Status { get; set; } = ExerciseStatus.Pending;

    /// <summary>Cuándo se terminó o se saltó; null si sigue pendiente.</summary>
    public DateTime? CompletedAt { get; set; }
    public ICollection<WorkoutSet> Sets { get; set; } = new List<WorkoutSet>();
}