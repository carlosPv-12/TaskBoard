namespace TaskBoard.Api.Dtos;

public class RoutineDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsArchived { get; set; }
    public int? DayOfWeek { get; set; }
    public string? Description { get; set; }
    public string? Color { get; set; }
    public List<RoutineExerciseDto> Exercises { get; set; } = new();
}