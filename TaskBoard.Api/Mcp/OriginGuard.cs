namespace TaskBoard.Api.Mcp;

/// <summary>
/// Un navegador siempre manda Origin: así una web cualquiera no puede usar /mcp desde el navegador
/// del usuario. Los clientes que no son navegadores (Claude Code, el conector) no la envían.
/// </summary>
public static class OriginGuard
{
    private static readonly HashSet<string> Allowed =
        new(StringComparer.OrdinalIgnoreCase) { "https://claude.ai", "https://claude.com" };

    public static bool IsAllowed(string? origin) => string.IsNullOrEmpty(origin) || Allowed.Contains(origin);

    public static IApplicationBuilder UseMcpOriginGuard(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/mcp") && !IsAllowed(context.Request.Headers.Origin))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next();
        });
}
