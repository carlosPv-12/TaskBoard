namespace TaskBoard.Api.Models;

public class Exercise
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MuscleGroup { get; set; } = string.Empty;
    public ExerciseType Type { get; set; } = ExerciseType.Strength;

    public int UserId { get; set; }

    public LoadMode LoadMode { get; set; } = LoadMode.External;

    /// <summary>Parte del peso corporal que mueves (solo con LoadMode.Bodyweight).</summary>
    public decimal? BodyweightFactor { get; set; }

    /// <summary>Las repeticiones son por lado.</summary>
    public bool IsUnilateral { get; set; }

    /// <summary>Lista separada por comas; cada uno cuenta media serie.</summary>
    public string SecondaryMuscleGroups { get; set; } = string.Empty;

    /// <summary>Ya se revisó cómo se carga: la clasificación automática no lo toca.</summary>
    public bool LoadConfigured { get; set; }
}
