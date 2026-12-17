namespace TaskBoard.Api.Models;

/// <summary>Una llamada hecha con un token. Nunca guarda argumentos, resultados ni el token.</summary>
public class ApiAuditLog
{
    public long Id { get; set; }
    public int ApiTokenId { get; set; }
    public ApiToken? ApiToken { get; set; }
    public DateTime At { get; set; }
    public string Tool { get; set; } = string.Empty;
    public bool Success { get; set; }
    public int DurationMs { get; set; }
}
