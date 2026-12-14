namespace TaskBoard.Api.Dtos;

public class WorkoutSetDto
{
    public int Id { get; set; }
    public int SetNumber { get; set; }
    public decimal? Weight { get; set; }
    public int? Reps { get; set; }
    public int? DurationSeconds { get; set; }
    public decimal? DistanceKm { get; set; }

    /// <summary>Kilos que cuentan de verdad; null si no hay carga medible.</summary>
    public decimal? EffectiveLoadKg { get; set; }

    /// <summary>Carga efectiva × repeticiones (× 2 si es por lado).</summary>
    public decimal VolumeKg { get; set; }
}
