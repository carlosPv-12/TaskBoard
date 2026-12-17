namespace TaskBoard.Api.Dtos;

public class ExerciseOverviewDto
{
    public int ExerciseId { get; set; }

    /// <summary>Rutinas sin archivar que lo incluyen.</summary>
    public List<string> Routines { get; set; } = new();

    public DateOnly? LastDate { get; set; }
    public decimal? LastWeight { get; set; }
    public int? LastReps { get; set; }
    public int? LastSeconds { get; set; }
}
