using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class WorkoutSessionDto
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }

    /// <summary>Rutinas cargadas en el entreno, en el orden en que se añadieron.</summary>
    public List<SessionRoutineDto> Routines { get; set; } = new();

    /// <summary>Primera rutina (compatibilidad con clientes antiguos).</summary>
    public int? RoutineId { get; set; }

    /// <summary>Nombres unidos: "Pecho + Abdominales". Null si es un entreno libre.</summary>
    public string? RoutineName { get; set; }

    public int? DurationMinutes { get; set; }

    public SessionStatus Status { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public int? SessionRpe { get; set; }
    public string? Notes { get; set; }

    /// <summary>Hora de la última serie apuntada (solo en el detalle).</summary>
    public DateTime? LastSetAt { get; set; }

    /// <summary>Peso corporal que se usa para calcular la carga (null si no hay mediciones).</summary>
    public decimal? BodyWeightKg { get; set; }
    public List<SessionExerciseDto> Exercises { get; set; } = new();
}
