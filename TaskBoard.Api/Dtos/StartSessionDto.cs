namespace TaskBoard.Api.Dtos;

public class StartSessionDto
{
    /// <summary>Rutinas que se cargan; vacío = entreno libre.</summary>
    public List<int> RoutineIds { get; set; } = new();

    /// <summary>Día del entreno según el móvil (la hora del servidor es UTC). Si falta, hoy.</summary>
    public DateOnly? Date { get; set; }
}
