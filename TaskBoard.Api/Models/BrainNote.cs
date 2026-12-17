namespace TaskBoard.Api.Models;

/// <summary>Caché de una nota del cerebro. La fuente de verdad es el repositorio de GitHub.</summary>
public class BrainNote
{
    public string Path { get; set; } = string.Empty;
    public string Sha { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    /// <summary>JSON con las claves del encabezado.</summary>
    public string Frontmatter { get; set; } = "{}";
    public string Content { get; set; } = string.Empty;
    /// <summary>JSON con los destinos de los [[enlaces]].</summary>
    public string Links { get; set; } = "[]";
    /// <summary>Cuándo cambió en la caché.</summary>
    public DateTime UpdatedAt { get; set; }
    public DateTime SyncedAt { get; set; }
}

/// <summary>Lo que se ha apuntado desde la app o el conector, para saber si ya se procesó.</summary>
public class BrainCapture
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    /// <summary>Identificador que pone la app: reintentar el envío no duplica la captura.</summary>
    public string? ClientId { get; set; }
    public string Path { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? Link { get; set; }
    public string Source { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
