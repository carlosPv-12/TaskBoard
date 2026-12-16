using System.ComponentModel.DataAnnotations;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class CreateExerciseDto
{
    [Required]
    [MinLength(2)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string MuscleGroup { get; set; } = string.Empty;

    /// <summary>"Strength" o "Time". Si no se envía, fuerza.</summary>
    public ExerciseType Type { get; set; } = ExerciseType.Strength;

    // Los campos de carga son opcionales: si un cliente antiguo no los envía, no se cambian
    public LoadMode? LoadMode { get; set; }

    [Range(0, 1.2, ErrorMessage = "El factor de peso corporal debe estar entre 0 y 1,2.")]
    public decimal? BodyweightFactor { get; set; }

    public bool? IsUnilateral { get; set; }

    [MaxLength(6)]
    public List<string>? SecondaryMuscleGroups { get; set; }
}
