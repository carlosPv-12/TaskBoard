namespace TaskBoard.Api.Dtos;

/// <summary>Hábito que se marca al terminar un entreno: null = el llamado "Gimnasio"; 0 = ninguno.</summary>
public class GymSettingsDto
{
    public int? GymHabitId { get; set; }
}
