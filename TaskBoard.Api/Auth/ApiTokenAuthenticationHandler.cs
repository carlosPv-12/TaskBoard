using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Auth;

/// <summary>
/// Autenticación con token personal (tb_pat_...). La usan /mcp y la publicación del APK: el resto de la
/// API REST sigue exigiendo la sesión normal, así que un token con pocos permisos no abre nada más.
/// </summary>
public class ApiTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ApiTokenService tokens) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiToken";
    public const string TokenIdClaim = "token_id";
    public const string ScopeClaim = "scope";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();

        var token = await tokens.ValidateAsync(header[7..].Trim(), Context.Connection.RemoteIpAddress?.ToString());
        if (token is null) return AuthenticateResult.Fail("Token no válido, caducado o revocado.");

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, token.UserId.ToString()),
            new(TokenIdClaim, token.Id.ToString())
        };
        claims.AddRange(token.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => new Claim(ScopeClaim, s)));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer realm=\"TaskBoard\"";
        return Task.CompletedTask;
    }
}
