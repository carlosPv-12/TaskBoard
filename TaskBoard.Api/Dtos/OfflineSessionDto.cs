using System.ComponentModel.DataAnnotations;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

/// <summary>
/// Un entreno apuntado (en parte o del todo) sin conexión. Se envía entero y se puede reenviar las veces
/// que haga falta: el servidor lo identifica por el ClientId de la dirección y deja el mismo resultado.
/// </summary>
public class OfflineSessionDto
{
    /// <summary>El entreno en el servidor, si ya existía cuando se cortó la conexión.</summary>
    public int? SessionId { get; set; }

    public DateOnly Date { get; set; }

    [MaxLength(10)]
    public List<int> RoutineIds { get; set; } = [];

    public DateTime? StartedAt { get; set; }

    /// <summary>Null si el entreno sigue en curso en el móvil.</summary>
    public DateTime? FinishedAt { get; set; }

    [Range(1, 10)]
    public int? SessionRpe { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [MaxLength(60)]
    public List<OfflineExerciseDto> Exercises { get; set; } = [];
}

public class OfflineExerciseDto
{
    public int ExerciseId { get; set; }

    /// <summary>Si en el móvil se cambió por otro un ejercicio que el servidor ya tenía: cuál era.</summary>
    public int? ReplacesExerciseId { get; set; }

    /// <summary>Null = no tocar (clientes antiguos).</summary>
    public ExerciseStatus? Status { get; set; }
    public DateTime? CompletedAt { get; set; }

    [MaxLength(200)]
    public List<OfflineSetDto> Sets { get; set; } = [];
}

public class OfflineSetDto : CreateWorkoutSetDto
{
    /// <summary>Cuándo se apuntó en el móvil.</summary>
    public DateTime? CreatedAt { get; set; }
}
