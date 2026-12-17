using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Creación y validación de los tokens personales.</summary>
public class ApiTokenService(AppDbContext context, MadridClock clock)
{
    public const string TokenPrefix = "tb_pat_";
    public static readonly int[] AllowedDays = [30, 90, 365];
    public const int MaxPublishDays = 30;

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Crea el token. El texto en claro solo existe en lo que devuelve este método.</summary>
    public async Task<(ApiToken Entity, string Token)> CreateAsync(
        int userId, string name, IEnumerable<string> scopes, int days)
    {
        var token = TokenPrefix + Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var now = clock.UtcNow;

        var entity = new ApiToken
        {
            UserId = userId,
            Name = name.Trim(),
            Prefix = token[..12],
            TokenHash = Hash(token),
            Scopes = string.Join(' ', scopes.Distinct().Order()),
            CreatedAt = now,
            ExpiresAt = now.AddDays(days)
        };

        context.ApiTokens.Add(entity);
        await context.SaveChangesAsync();
        return (entity, token);
    }

    /// <summary>El token vigente que corresponde al texto, o null. Anota el último uso (una vez por minuto).</summary>
    public async Task<ApiToken?> ValidateAsync(string token, string? ip)
    {
        if (!token.StartsWith(TokenPrefix, StringComparison.Ordinal) || token.Length > 100) return null;

        var hash = Hash(token);
        var entity = await context.ApiTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (entity is null || !CryptographicOperations.FixedTimeEquals(entity.TokenHash, hash)) return null;

        var now = clock.UtcNow;
        if (entity.RevokedAt is not null || entity.ExpiresAt <= now) return null;

        if (entity.LastUsedAt is null || now - entity.LastUsedAt >= TimeSpan.FromMinutes(1))
        {
            entity.LastUsedAt = now;
            entity.LastUsedIp = ip is { Length: > 45 } ? ip[..45] : ip;
            await context.SaveChangesAsync();
        }

        return entity;
    }

    /// <summary>Revoca todos los tokens del usuario. No guarda: lo hace quien llama.</summary>
    public static async Task RevokeAllAsync(AppDbContext context, int userId, DateTime now)
    {
        var tokens = await context.ApiTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync();
        foreach (var token in tokens) token.RevokedAt = now;
    }
}
