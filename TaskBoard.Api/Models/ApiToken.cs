namespace TaskBoard.Api.Models;

/// <summary>Token personal para que otra aplicación (Claude) use TaskBoard. Solo se guarda su hash.</summary>
public class ApiToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Primeros caracteres del token, para reconocerlo en la lista.</summary>
    public string Prefix { get; set; } = string.Empty;

    /// <summary>SHA-256 del token completo.</summary>
    public byte[] TokenHash { get; set; } = [];

    /// <summary>Permisos separados por espacios.</summary>
    public string Scopes { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public string? LastUsedIp { get; set; }

    /// <summary>Revocar es poner fecha: la fila nunca se borra.</summary>
    public DateTime? RevokedAt { get; set; }
}
