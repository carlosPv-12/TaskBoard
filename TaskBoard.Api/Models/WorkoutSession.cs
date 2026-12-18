namespace TaskBoard.Api.Models;

public class WorkoutSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    /// <summary>
    /// Identificador que pone la app al apuntar un entreno sin conexión: volver a enviarlo no lo duplica.
    /// Null en los entrenos creados con conexión.
    /// </summary>
    public string? ClientId { get; set; }
    public DateOnly Date { get; set; }
    public int? DurationMinutes { get; set; }

    /// <summary>Null en los entrenos registrados a posteriori desde el calendario.</summary>
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }

    /// <summary>Por defecto terminado: solo "Empezar" crea uno en curso.</summary>
    public SessionStatus Status { get; set; } = SessionStatus.Finished;

    /// <summary>¿Cómo de duro fue? 1-10.</summary>
    public int? SessionRpe { get; set; }
    public string? Notes { get; set; }

    /// <summary>Copia del peso del día al terminar, para que el historial no cambie si editas mediciones.</summary>
    public decimal? BodyWeightKg { get; set; }
    public ICollection<SessionExercise> SessionExercises { get; set; } = new List<SessionExercise>();
    public ICollection<WorkoutSessionRoutine> SessionRoutines { get; set; } = new List<WorkoutSessionRoutine>();
}