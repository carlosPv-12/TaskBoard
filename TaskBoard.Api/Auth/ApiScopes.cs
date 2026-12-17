namespace TaskBoard.Api.Auth;

/// <summary>Permisos que puede tener un token personal.</summary>
public static class ApiScopes
{
    public const string BrainRead = "brain:read";
    public const string BrainWrite = "brain:write";
    public const string GymRead = "gym:read";
    public const string GymWrite = "gym:write";
    public const string HabitsRead = "habits:read";
    public const string HabitsWrite = "habits:write";
    public const string TasksRead = "tasks:read";
    public const string TasksWrite = "tasks:write";
    public const string DayRead = "day:read";
    public const string DayWrite = "day:write";
    public const string TimeWrite = "time:write";
    /// <summary>Publicar el APK (REST, no hay herramienta MCP).</summary>
    public const string AppPublish = "app:publish";

    public static readonly IReadOnlyList<string> All =
    [
        BrainRead, BrainWrite, GymRead, GymWrite, HabitsRead, HabitsWrite,
        TasksRead, TasksWrite, DayRead, DayWrite, TimeWrite, AppPublish
    ];
}
