namespace TaskBoard.Api.Models;

/// <summary>Cómo va un ejercicio dentro de un entreno. «A medias» no es un estado: es Pending con series.</summary>
public enum ExerciseStatus
{
    Pending = 0,
    Done = 1,
    Skipped = 2
}
