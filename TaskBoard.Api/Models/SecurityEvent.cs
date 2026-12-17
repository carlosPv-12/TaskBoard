namespace TaskBoard.Api.Models;

/// <summary>Algo raro o recuperado en una renovación de sesión. Se ve en Ajustes → Conexiones.</summary>
public class SecurityEvent
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime At { get; set; }
    public string Type { get; set; } = string.Empty;

    /// <summary>Solo el principio del identificador de la instalación.</summary>
    public string? Device { get; set; }
    public string? Ip { get; set; }
}

public static class SecurityEventTypes
{
    public const string Recovered = "recovered";
    public const string Reuse = "reuse";
    public const string OtherDevice = "other-device";
}
