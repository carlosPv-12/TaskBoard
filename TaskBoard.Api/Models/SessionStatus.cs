namespace TaskBoard.Api.Models;

public enum SessionStatus
{
    /// <summary>Entreno empezado y sin terminar. Solo puede haber uno por usuario.</summary>
    InProgress = 0,

    Finished = 1
}
