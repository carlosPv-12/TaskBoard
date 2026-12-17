using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

/// <summary>VersionCode = 0 → no hay ninguna versión publicada.</summary>
public record AppVersionDto(int VersionCode, string VersionName, string Url);

/// <summary>
/// El APK: última versión, descarga y publicación (scripts/publicar-apk.ps1). Publica solo la cuenta
/// App:OwnerEmail (o Brain:OwnerEmail), con su sesión o con un token app:publish.
/// </summary>
[ApiController]
[Route("api/app")]
public class AppController(
    IConfiguration configuration, ReleaseStore releases, AppDbContext context, MadridClock clock) : ControllerBase
{
    private const string ApkType = "application/vnd.android.package-archive";
    private const string DownloadPath = "/api/app/download/taskboard.apk";

    public const string DefaultPublicUrl = "https://taskboard.capeva26.com";
    public const string DefaultPackage = "com.capeva26.taskboard";
    public const string AuditName = "app_publicar";

    // La dirección sale de la configuración, no de la cabecera Host, que la pone quien llama
    private string DownloadUrl =>
        (configuration["App:PublicUrl"] is { Length: > 0 } url ? url.TrimEnd('/') : DefaultPublicUrl) + DownloadPath;

    [HttpGet("version")]
    [AllowAnonymous]
    public AppVersionDto Version()
    {
        var current = releases.Current();
        return new(current?.VersionCode ?? 0, current?.VersionName ?? "", DownloadUrl);
    }

    [HttpGet("download/taskboard.apk")]
    [AllowAnonymous]
    public IActionResult Download()
    {
        var current = releases.Current();
        if (current is null) return NotFound();

        Response.Headers.CacheControl = "no-cache";
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(releases.PathOf(current), ApkType,
            $"taskboard-{current.VersionName}.apk", enableRangeProcessing: true);
    }

    /// <summary>El cuerpo de la petición es el APK tal cual.</summary>
    [HttpPost("releases")]
    [Authorize(AuthenticationSchemes = "Bearer," + ApiTokenAuthenticationHandler.SchemeName)]
    [EnableRateLimiting("publish")]
    [RequestSizeLimit(ReleaseStore.MaxBytes)]
    public async Task<IActionResult> Publish(CancellationToken cancel)
    {
        var tokenClaim = User.FindFirst(ApiTokenAuthenticationHandler.TokenIdClaim);
        if (tokenClaim is not null && !User.HasClaim(ApiTokenAuthenticationHandler.ScopeClaim, ApiScopes.AppPublish))
            return Forbidden($"Este token no tiene permiso {ApiScopes.AppPublish}.");

        var owner = configuration["App:OwnerEmail"] is { Length: > 0 } email ? email : configuration["Brain:OwnerEmail"];
        var userId = User.GetUserId();
        var mine = await context.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(cancel);
        if (string.IsNullOrWhiteSpace(owner) || !string.Equals(mine, owner.Trim(), StringComparison.OrdinalIgnoreCase))
            return Forbidden("Esta cuenta no puede publicar la app.");

        if (Request.ContentLength > ReleaseStore.MaxBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = "El APK es demasiado grande." });

        // Sin huella configurada no se publica nada
        var certificate = (configuration["App:SigningCertSha256"] ?? "").Replace(":", "").Trim().ToUpperInvariant();
        if (certificate.Length != 64 || !certificate.All(char.IsAsciiHexDigit))
            throw new RuleException("Falta App__SigningCertSha256, la huella del certificado de firma (README).");

        var success = false;
        try
        {
            var package = configuration["App:Package"] is { Length: > 0 } configured ? configured : DefaultPackage;
            var release = await releases.PublishAsync(Request.Body, package, certificate, cancel);
            if (release is null)
                return Conflict(new
                {
                    error = $"El versionCode no es mayor que el publicado ({releases.Current()!.VersionCode}). "
                        + "Súbelo en android/app/build.gradle."
                });

            success = true;
            return Ok(new { release.VersionCode, release.VersionName, release.Size, release.Sha256, Url = DownloadUrl });
        }
        finally
        {
            // Con token, la publicación (o el intento) queda en Ajustes → Conexiones
            if (tokenClaim is not null)
            {
                context.ApiAuditLogs.Add(new ApiAuditLog
                {
                    ApiTokenId = int.Parse(tokenClaim.Value), At = clock.UtcNow, Tool = AuditName, Success = success
                });
                await context.SaveChangesAsync(CancellationToken.None);
            }
        }
    }

    private ObjectResult Forbidden(string message) => StatusCode(StatusCodes.Status403Forbidden, new { error = message });
}
