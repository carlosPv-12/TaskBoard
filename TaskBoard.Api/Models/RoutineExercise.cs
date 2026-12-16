namespace TaskBoard.Api.Models;

public class RoutineExercise
{
    public int Id { get; set; }
    public int RoutineId { get; set; }
    public Routine? Routine { get; set; }
    public int ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }
    public int Order { get; set; }

    // Objetivo del ejercicio dentro de la rutina (todo opcional)
    public int? TargetSets { get; set; }
    public int? TargetRepsMin { get; set; }
    public int? TargetRepsMax { get; set; }
    public int? TargetRir { get; set; }
    public int? TargetSeconds { get; set; }
    public int? RestSeconds { get; set; }
    public string? Notes { get; set; }

    /// <summary>Mismo número = superserie.</summary>
    public int? SupersetGroup { get; set; }
}