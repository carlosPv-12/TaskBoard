using System.ComponentModel.DataAnnotations;

namespace TaskBoard.Api.Dtos;

public class CreateRoutineDto
{
    [Required]
    [MinLength(3)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    public List<int> ExerciseIds { get; set; } = new();

    /// <summary>Objetivos, uno por ejercicio y en el mismo orden que ExerciseIds.</summary>
    public List<RoutineExerciseTargetDto>? Targets { get; set; }

    [Range(1, 7)]
    public int? DayOfWeek { get; set; }

    [MaxLength(300)]
    public string? Description { get; set; }

    [MaxLength(20)]
    public string? Color { get; set; }
}