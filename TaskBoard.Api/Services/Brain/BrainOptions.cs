namespace TaskBoard.Api.Services.Brain;

/// <summary>Sección «Brain» de la configuración. El token nunca va en el repositorio.</summary>
public class BrainOptions
{
    public string? GitHubToken { get; set; }
    public string Repo { get; set; } = "carlosPv-12/cerebro-2027";
    public string Branch { get; set; } = "main";
    public int SyncMinutes { get; set; } = 5;

    /// <summary>La única cuenta que puede ver el cerebro. Sin ella, nadie.</summary>
    public string? OwnerEmail { get; set; }

    /// <summary>Solo se respeta en desarrollo, para probar contra un GitHub simulado.</summary>
    public string? ApiUrl { get; set; }

    public bool Configured => !string.IsNullOrWhiteSpace(GitHubToken) && !string.IsNullOrWhiteSpace(OwnerEmail);
}
