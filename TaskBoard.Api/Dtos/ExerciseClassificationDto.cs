using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

/// <summary>Cambio que propone (o ha aplicado) la clasificación automática.</summary>
public class ExerciseClassificationDto
{
    public int ExerciseId { get; set; }
    public string Name { get; set; } = string.Empty;
    public LoadMode LoadMode { get; set; }
    public decimal? BodyweightFactor { get; set; }
    public bool IsUnilateral { get; set; }
    public List<string> SecondaryMuscleGroups { get; set; } = new();
}
