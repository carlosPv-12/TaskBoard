using System.ComponentModel.DataAnnotations;

namespace TaskBoard.Api.Dtos;

public class CreateApiTokenDto
{
    [Required, StringLength(60, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, MinLength(1)]
    public List<string> Scopes { get; set; } = new();

    /// <summary>30, 90 o 365.</summary>
    public int Days { get; set; }
}

public class ApiTokenDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Prefix { get; set; } = string.Empty;
    public List<string> Scopes { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

/// <summary>Solo al crear: es la única vez que el token viaja en claro.</summary>
public class CreatedApiTokenDto : ApiTokenDto
{
    public string Token { get; set; } = string.Empty;
}

public class ApiAuditEntryDto
{
    public DateTime At { get; set; }
    public string TokenName { get; set; } = string.Empty;
    public string Tool { get; set; } = string.Empty;
    public bool Success { get; set; }
    public int DurationMs { get; set; }
}
