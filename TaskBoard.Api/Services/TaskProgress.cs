using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>El % de una tarea, calculado siempre en el servidor.</summary>
public static class TaskProgress
{
    public static int Percent(TaskItem task, int subtasksDone, int subtasksTotal, int trackedSeconds)
    {
        if (task.Status == TaskState.Done) return 100;

        var percent = task.ProgressMode switch
        {
            ProgressMode.Subtasks => subtasksTotal == 0 ? 0 : 100.0 * subtasksDone / subtasksTotal,
            ProgressMode.Time => task.TargetMinutes is > 0 ? 100.0 * trackedSeconds / (task.TargetMinutes.Value * 60) : 0,
            _ => task.ProgressPercent ?? 0
        };

        // Hacia abajo: no se enseña un 100 % hasta que de verdad está completo
        return (int)Math.Clamp(Math.Floor(percent), 0, 100);
    }
}
