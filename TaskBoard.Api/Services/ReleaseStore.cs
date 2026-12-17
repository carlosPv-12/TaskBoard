using System.Security.Cryptography;
using System.Text.Json;

namespace TaskBoard.Api.Services;

public record ApkRelease(int VersionCode, string VersionName, string File, long Size, string Sha256, DateTime PublishedAt);

/// <summary>
/// El APK publicado y sus datos (release.json), en la carpeta App:ReleasesPath. En producción es un
/// volumen persistente: sin él, cada despliegue borraría la publicación.
/// </summary>
public class ReleaseStore(IConfiguration configuration, IHostEnvironment environment, TimeProvider time)
{
    public const long MaxBytes = 100 * 1024 * 1024;
    private const int KeptFiles = 3;

    // Una publicación cada vez: comprobar la versión y sustituirla es una sola operación
    private readonly SemaphoreSlim _publishing = new(1, 1);

    private string Folder => configuration["App:ReleasesPath"] is { Length: > 0 } path
        ? path
        : Path.Combine(environment.ContentRootPath, "releases");

    private string Index => Path.Combine(Folder, "release.json");

    public string PathOf(ApkRelease release) => Path.Combine(Folder, Path.GetFileName(release.File));

    public ApkRelease? Current()
    {
        if (!File.Exists(Index)) return null;
        var release = JsonSerializer.Deserialize<ApkRelease>(File.ReadAllText(Index));
        return release is not null && File.Exists(PathOf(release)) ? release : null;
    }

    /// <summary>Lanza RuleException si no es un APK publicable; devuelve null si la versión no es mayor.</summary>
    public async Task<ApkRelease?> PublishAsync(
        Stream body, string package, string certificate, CancellationToken cancel)
    {
        await _publishing.WaitAsync(cancel);
        var upload = Path.Combine(Folder, "subida.tmp");
        try
        {
            Directory.CreateDirectory(Folder);
            var size = await SaveAsync(body, upload, cancel);

            var apk = ApkInfo.Read(upload);
            if (apk.Package != package) throw new RuleException($"El APK es de «{apk.Package}», no de «{package}».");
            if (apk.Debuggable) throw new RuleException("Es un APK de depuración: publica el de release.");
            if (apk.SignerCertificates.Any(c => c != certificate))
                throw new RuleException("El APK está firmado con otra clave.");
            if (apk.VersionCode <= (Current()?.VersionCode ?? 0)) return null;

            string hash;
            await using (var saved = File.OpenRead(upload))
                hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(saved, cancel));

            var release = new ApkRelease(apk.VersionCode, apk.VersionName,
                $"taskboard-{apk.VersionCode}.apk", size, hash, time.GetUtcNow().UtcDateTime);
            File.Move(upload, PathOf(release), overwrite: true);

            // Primero el archivo, después el anuncio; y el anuncio se sustituye de una vez
            await File.WriteAllTextAsync(Index + ".tmp", JsonSerializer.Serialize(release), cancel);
            File.Move(Index + ".tmp", Index, overwrite: true);

            Prune();
            return release;
        }
        finally
        {
            File.Delete(upload);
            _publishing.Release();
        }
    }

    private static async Task<long> SaveAsync(Stream body, string path, CancellationToken cancel)
    {
        await using var file = File.Create(path);
        var buffer = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(buffer, cancel)) > 0)
        {
            if (file.Length + read > MaxBytes) throw new RuleException("El APK es demasiado grande.");
            await file.WriteAsync(buffer.AsMemory(0, read), cancel);
        }
        return file.Length;
    }

    private void Prune()
    {
        var old = new DirectoryInfo(Folder).GetFiles("taskboard-*.apk")
            .OrderByDescending(f => int.TryParse(f.Name["taskboard-".Length..^4], out var code) ? code : 0)
            .Skip(KeptFiles);
        foreach (var file in old) file.Delete();
    }
}
