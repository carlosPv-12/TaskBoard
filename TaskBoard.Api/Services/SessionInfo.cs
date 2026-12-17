using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Instalaciones (deviceId) y cierre de sesiones.</summary>
public static partial class SessionInfo
{
    public const string DeviceHeader = "X-Device-Id";

    public static string? DeviceId(HttpRequest request)
    {
        var value = request.Headers[DeviceHeader].ToString();
        return ValidId().IsMatch(value) ? value : null;
    }

    public static string? Short(string? deviceId) => deviceId?[..8];

    /// <summary>Un nombre legible a partir del navegador; el WebView de la app se marca con «; wv)».</summary>
    public static string DeviceName(HttpRequest request)
    {
        var agent = request.Headers.UserAgent.ToString();
        if (agent.Contains("; wv)")) return "App de Android";

        var system = agent.Contains("Android") ? "Android"
            : agent.Contains("iPhone") || agent.Contains("iPad") ? "iOS"
            : agent.Contains("Windows") ? "Windows"
            : agent.Contains("Mac OS") ? "Mac"
            : agent.Contains("Linux") ? "Linux"
            : null;
        var browser = agent.Contains("Edg") ? "Edge"
            : agent.Contains("Firefox") ? "Firefox"
            : agent.Contains("Chrome") ? "Chrome"
            : agent.Contains("Safari") ? "Safari"
            : "Navegador";
        return system is null ? "Dispositivo desconocido" : $"{browser} en {system}";
    }

    /// <summary>Cierra la sesión de ese token: toda su instalación, incluidos los tokens ya rotados.</summary>
    public static async Task CloseAsync(AppDbContext context, RefreshToken token, DateTime now)
    {
        var chain = token.DeviceId is null
            ? context.RefreshTokens.Where(r => r.Id == token.Id)
            : context.RefreshTokens.Where(r => r.UserId == token.UserId && r.DeviceId == token.DeviceId);
        await CloseAsync(chain, now);
        await context.SaveChangesAsync();
    }

    /// <summary>No guarda: forma parte del mismo cambio que la contraseña.</summary>
    public static Task CloseAllAsync(AppDbContext context, int userId, DateTime now) =>
        CloseAsync(context.RefreshTokens.Where(r => r.UserId == userId), now);

    private static async Task CloseAsync(IQueryable<RefreshToken> tokens, DateTime now)
    {
        foreach (var token in await tokens.Where(r => r.ClosedAt == null).ToListAsync())
        {
            token.ClosedAt = now;
            token.RevokedAt ??= now;
        }
    }

    [GeneratedRegex("^[A-Za-z0-9-]{16,64}$")]
    private static partial Regex ValidId();
}
