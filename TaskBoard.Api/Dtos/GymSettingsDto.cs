using System.ComponentModel.DataAnnotations;

namespace TaskBoard.Api.Dtos;

/// <summary>Ajustes del gimnasio. Hábito que se marca al terminar un entreno: null = el llamado "Gimnasio"; 0 = ninguno.</summary>
public class GymSettingsDto
{
    public const int DefaultBasicRest = 120;
    public const int DefaultOtherRest = 75;

    public int? GymHabitId { get; set; }

    /// <summary>Descanso por defecto en los ejercicios básicos (sentadilla, peso muerto, press, remo, dominadas).</summary>
    [Range(15, 900)]
    public int RestBasicSeconds { get; set; } = DefaultBasicRest;

    /// <summary>Descanso por defecto en el resto de ejercicios.</summary>
    [Range(15, 900)]
    public int RestOtherSeconds { get; set; } = DefaultOtherRest;
}
