using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class ExerciseDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MuscleGroup { get; set; } = string.Empty;
    public ExerciseType Type { get; set; }
    public LoadMode LoadMode { get; set; }
    public decimal? BodyweightFactor { get; set; }
    public bool IsUnilateral { get; set; }
    public List<string> SecondaryMuscleGroups { get; set; } = new();
}
