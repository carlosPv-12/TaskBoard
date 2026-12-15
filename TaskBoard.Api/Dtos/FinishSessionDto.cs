using System.ComponentModel.DataAnnotations;

namespace TaskBoard.Api.Dtos;

public class FinishSessionDto
{
    [Range(1, 10, ErrorMessage = "La dureza va de 1 a 10.")]
    public int? SessionRpe { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Para cerrar un entreno olvidado a la hora de su última serie. Si falta, ahora.</summary>
    public DateTime? FinishedAt { get; set; }
}
