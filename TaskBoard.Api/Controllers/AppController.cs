using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TaskBoard.Api.Controllers;

/// <summary>VersionCode = 0 → no hay ninguna versión anunciada.</summary>
public record AppVersionDto(int VersionCode, string VersionName, string Url);

/// <summary>
/// Última versión del APK, para que la app avise. Se anuncia con las variables App__Release__VersionCode y
/// App__Release__VersionName, después de subir el archivo (README, «Publicar una versión»).
/// </summary>
[ApiController]
[Route("api/app")]
[AllowAnonymous]
public class AppController(IConfiguration configuration) : ControllerBase
{
    public const string DefaultUrl = "https://app.capeva26.com/descargas/taskboard.apk";

    [HttpGet("version")]
    public AppVersionDto Version()
    {
        var release = configuration.GetSection("App:Release");
        var url = release["Url"];
        return new(
            int.TryParse(release["VersionCode"], out var code) && code > 0 ? code : 0,
            release["VersionName"] ?? "",
            string.IsNullOrWhiteSpace(url) ? DefaultUrl : url);
    }
}
