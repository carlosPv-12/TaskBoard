using System.ComponentModel.DataAnnotations;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

/// <summary>Sirve para crear y para editar el detalle (lo que venga vacío se queda vacío).</summary>
public class CreateTaskDto
{
    [Required]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    public TaskKind Kind { get; set; } = TaskKind.Simple;
    public int? AreaId { get; set; }

    /// <summary>Solo al crear: la tarea de la que es subtarea.</summary>
    public int? ParentId { get; set; }
    public string? Description { get; set; }
    public string? Url { get; set; }
    public TaskState? Status { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public int? TargetMinutes { get; set; }
    public ProgressMode? ProgressMode { get; set; }
    public int? ProgressPercent { get; set; }
}
