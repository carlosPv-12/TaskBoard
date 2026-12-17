using System.Diagnostics;
using System.Reflection;
using System.Security.Claims;
using System.Threading.RateLimiting;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Mcp;

/// <summary>
/// Puerta común de todas las herramientas: permiso, límite de peticiones, registro de uso
/// y errores sin detalles internos.
/// </summary>
public sealed class ToolGate : IDisposable
{
    public const int ReadsPerMinute = 60;
    public const int WritesPerMinute = 20;

    private record ToolInfo(string Scope, bool ReadOnly);

    private readonly Dictionary<string, ToolInfo> _tools;

    private readonly PartitionedRateLimiter<(int Token, bool ReadOnly)> _limiter =
        PartitionedRateLimiter.Create<(int Token, bool ReadOnly), (int, bool)>(key =>
            RateLimitPartition.GetFixedWindowLimiter((key.Token, key.ReadOnly), k => new FixedWindowRateLimiterOptions
            {
                PermitLimit = k.Item2 ? ReadsPerMinute : WritesPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    public ToolGate(IEnumerable<Type> toolTypes)
    {
        _tools = toolTypes
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            .Select(m => (Method: m, Tool: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(x => x.Tool is not null)
            .ToDictionary(
                x => x.Tool!.Name ?? x.Method.Name,
                x => new ToolInfo(
                    x.Method.GetCustomAttribute<RequiresScopeAttribute>()?.Scope
                        ?? throw new InvalidOperationException($"{x.Method.Name} no declara su permiso."),
                    x.Tool!.ReadOnly));
    }

    /// <summary>Herramienta → permiso que pide.</summary>
    public IReadOnlyDictionary<string, string> Scopes => _tools.ToDictionary(t => t.Key, t => t.Value.Scope);

    public async ValueTask<CallToolResult> InvokeAsync(
        string tool, ClaimsPrincipal user, IServiceProvider services, Func<ValueTask<CallToolResult>> next)
    {
        var logger = services.GetRequiredService<ILogger<ToolGate>>();
        var tokenId = int.Parse(user.FindFirstValue(ApiTokenAuthenticationHandler.TokenIdClaim)!);
        var watch = Stopwatch.StartNew();
        CallToolResult result;

        try
        {
            if (!_tools.TryGetValue(tool, out var info))
            {
                tool = "(desconocida)";
                result = Error("Esa herramienta no existe.");
            }
            else if (!user.HasClaim(ApiTokenAuthenticationHandler.ScopeClaim, info.Scope))
            {
                result = Error($"Este token no tiene permiso {info.Scope}.");
            }
            else
            {
                using var lease = _limiter.AttemptAcquire((tokenId, info.ReadOnly));
                result = lease.IsAcquired
                    ? await next()
                    : Error("Demasiadas peticiones. Espera un minuto y vuelve a intentarlo.");
            }
        }
        catch (Exception ex) when (ex is McpException or RuleException)
        {
            // Mensajes escritos a propósito para quien llama
            result = Error(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error en la herramienta {Tool}", tool);
            result = Error("No se ha podido completar la operación. Revisa los datos e inténtalo de nuevo.");
        }

        try
        {
            // Contexto propio: si la herramienta falló, el suyo puede tener cambios a medias
            await using var scope = services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.ApiAuditLogs.Add(new ApiAuditLog
            {
                ApiTokenId = tokenId,
                At = services.GetRequiredService<MadridClock>().UtcNow,
                Tool = tool,
                Success = result.IsError != true,
                DurationMs = (int)watch.ElapsedMilliseconds
            });
            await context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo registrar el uso de {Tool}", tool);
        }

        return result;
    }

    private static CallToolResult Error(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };

    public void Dispose() => _limiter.Dispose();
}
