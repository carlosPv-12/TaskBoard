namespace TaskBoard.Api.Models;

public class Routine
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsArchived { get; set; }

    /// <summary>Día en que toca (1 = lunes ... 7 = domingo).</summary>
    public int? DayOfWeek { get; set; }
    public string? Description { get; set; }
    public string? Color { get; set; }
    public ICollection<RoutineExercise> RoutineExercises { get; set; } = new List<RoutineExercise>();
}