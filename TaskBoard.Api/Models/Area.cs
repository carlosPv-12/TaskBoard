namespace TaskBoard.Api.Models;

/// <summary>Área del plan (Ciberseguridad, Inglés...). Cada usuario tiene las suyas.</summary>
public class Area
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int WeeklyGoalMinutes { get; set; }
    public int SortOrder { get; set; }
}
