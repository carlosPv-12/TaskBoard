using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Data;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public sealed class AppVersionTests : IDisposable
{
    private const string Owner = "carlos@test.local";

    // Certificados de mentira: el servidor solo compara su huella
    private static readonly byte[] MyCertificate = [1, 2, 3], OtherCertificate = [4, 5, 6];
    private static readonly string MyFingerprint = Convert.ToHexString(SHA256.HashData(MyCertificate));

    private readonly ApiFactory _app = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tb-releases-" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _web;

    public AppVersionTests()
    {
        _web = _app.WithWebHostBuilder(b =>
        {
            b.UseSetting("App:ReleasesPath", _folder);
            b.UseSetting("Brain:OwnerEmail", Owner);
            // Con dos puntos y en minúsculas, para comprobar que se admite como la escriba cualquiera
            b.UseSetting("App:SigningCertSha256", string.Join(':', MyFingerprint.ToLowerInvariant().Chunk(2)
                .Select(pair => new string(pair))));
        });
    }

    public void Dispose()
    {
        _web.Dispose();
        _app.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private async Task<string> TokenAsync(string email, params string[] scopes)
    {
        _ = _web.Server;
        using var scope = _web.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null) db.Users.Add(user = new() { Email = email, PasswordHash = "x" });
        await db.SaveChangesAsync();
        var (_, token) = await scope.ServiceProvider.GetRequiredService<ApiTokenService>()
            .CreateAsync(user.Id, "publicar", scopes, 30);
        return token;
    }

    private Task<string> OwnerTokenAsync() => TokenAsync(Owner, ApiScopes.AppPublish);

    private async Task<HttpResponseMessage> PublishAsync(string? token, byte[] apk)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/app/releases") { Content = new ByteArrayContent(apk) };
        request.Content.Headers.ContentType = new("application/vnd.android.package-archive");
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _web.CreateClient().SendAsync(request);
    }

    private Task<AppVersionDto?> VersionAsync() =>
        _web.CreateClient().GetFromJsonAsync<AppVersionDto>("/api/app/version");

    [Fact]
    public async Task Without_a_release_no_version_is_announced_and_there_is_nothing_to_download()
    {
        var version = await VersionAsync();

        Assert.Equal((0, ""), (version!.VersionCode, version.VersionName));
        Assert.Equal("https://taskboard.capeva26.com/api/app/download/taskboard.apk", version.Url);
        var download = await _web.CreateClient().GetAsync("/api/app/download/taskboard.apk");
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
    }

    [Fact]
    public async Task A_published_apk_is_announced_and_downloaded_byte_by_byte()
    {
        var apk = Apk(7, "1.6");

        var response = await PublishAsync(await OwnerTokenAsync(), apk);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = await VersionAsync();
        Assert.Equal((7, "1.6"), (version!.VersionCode, version.VersionName));
        var download = await _web.CreateClient().GetAsync("/api/app/download/taskboard.apk");
        Assert.Equal("application/vnd.android.package-archive", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(apk, await download.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public async Task A_version_that_is_not_higher_is_rejected_and_nothing_changes(int code)
    {
        var token = await OwnerTokenAsync();
        await PublishAsync(token, Apk(7, "1.6"));

        var response = await PublishAsync(token, Apk(code, "otra"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("1.6", (await VersionAsync())!.VersionName);
    }

    [Fact]
    public async Task Only_the_owner_with_the_publish_scope_can_publish()
    {
        var apk = Apk(7, "1.6");

        var anonymous = await PublishAsync(null, apk);
        var withoutScope = await PublishAsync(await TokenAsync(Owner, ApiScopes.GymRead), apk);
        var someoneElse = await PublishAsync(await TokenAsync("otro@test.local", ApiScopes.AppPublish), apk);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, withoutScope.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, someoneElse.StatusCode);
        Assert.Equal(0, (await VersionAsync())!.VersionCode);
    }

    [Fact]
    public async Task The_owner_can_also_publish_with_a_normal_session()
    {
        await OwnerTokenAsync(); // crea la cuenta
        using var scope = _web.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.Email == Owner);
        var session = scope.ServiceProvider.GetRequiredService<TokenService>().GenerateToken(user);

        var response = await PublishAsync(session, Apk(7, "1.6"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("basura")]
    [InlineData("sin firma")]
    [InlineData("depuración")]
    [InlineData("otro paquete")]
    public async Task What_is_not_a_release_of_this_app_is_rejected(string kind)
    {
        var apk = kind switch
        {
            "sin firma" => Apk(7, "1.6", signed: false),
            "depuración" => Apk(7, "1.6", debuggable: true),
            "otro paquete" => Apk(7, "1.6", package: "com.example.otra"),
            _ => Encoding.UTF8.GetBytes("esto no es un zip")
        };

        var response = await PublishAsync(await OwnerTokenAsync(), apk);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("error").GetString()));
        Assert.Equal(0, (await VersionAsync())!.VersionCode);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task An_apk_signed_with_another_key_is_rejected()
    {
        var token = await OwnerTokenAsync();

        var other = await PublishAsync(token, Apk(7, "1.6", v2: OtherCertificate));
        // Mi certificado en el bloque antiguo y otro en el que usa Android moderno
        var mixed = await PublishAsync(token, Apk(7, "1.6", v3: OtherCertificate));

        Assert.Equal(HttpStatusCode.BadRequest, other.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, mixed.StatusCode);
        Assert.Contains("otra clave", await other.Content.ReadAsStringAsync());
        Assert.Equal(0, (await VersionAsync())!.VersionCode);
    }

    [Fact]
    public async Task A_fake_end_record_in_the_zip_comment_does_not_fool_the_check()
    {
        var real = Apk(7, "1.6", v2: OtherCertificate);
        var mine = Apk(7, "1.6");
        // El comentario del ZIP real pasa a ser el final de otro APK, con mi certificado
        var end = real.Length - 22;
        BitConverter.GetBytes((ushort)mine.Length).CopyTo(real, end + 20);

        var response = await PublishAsync(await OwnerTokenAsync(), [.. real, .. mine]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await VersionAsync())!.VersionCode);
    }

    [Fact]
    public async Task Without_the_fingerprint_configured_nothing_is_published()
    {
        var token = await OwnerTokenAsync();
        using var unpinned = _web.WithWebHostBuilder(b => b.UseSetting("App:SigningCertSha256", ""));
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/app/releases") { Content = new ByteArrayContent(Apk(7, "1.6")) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await unpinned.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("App__SigningCertSha256", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(90, false)]
    [InlineData(365, false)]
    public async Task A_publishing_token_lasts_30_days_at_most(int days, bool allowed)
    {
        await OwnerTokenAsync();
        using var scope = _web.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.Email == Owner);
        var client = _web.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", scope.ServiceProvider.GetRequiredService<TokenService>().GenerateToken(user));

        var response = await client.PostAsJsonAsync("/api/tokens",
            new { name = "publicar", scopes = new[] { ApiScopes.AppPublish }, days });

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>Un APK mínimo: el manifiesto en XML binario, un dex vacío y el bloque de firma.</summary>
    private static byte[] Apk(
        int code, string name, string package = "com.capeva26.taskboard", bool debuggable = false, bool signed = true,
        byte[]? v2 = null, byte[]? v3 = null)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var manifest = zip.CreateEntry("AndroidManifest.xml").Open())
                manifest.Write(Manifest(code, name, package, debuggable));
            zip.CreateEntry("classes.dex");
        }
        if (!signed) return buffer.ToArray();

        var schemes = new List<(uint Id, byte[] Certificate)> { (0x7109871a, v2 ?? MyCertificate) };
        if (v3 is not null) schemes.Add((0xf05368c0, v3));
        return Sign(buffer.ToArray(), schemes);
    }

    /// <summary>Mete el bloque de firma (sin firmas: solo certificados) antes del directorio central.</summary>
    private static byte[] Sign(byte[] zip, List<(uint Id, byte[] Certificate)> schemes)
    {
        static byte[] Prefixed(params byte[][] parts) =>
            [.. BitConverter.GetBytes(parts.Sum(p => p.Length)), .. parts.SelectMany(p => p)];

        byte[] pairs = [.. schemes.SelectMany(scheme =>
        {
            var signedData = Prefixed(Prefixed(), Prefixed(Prefixed(scheme.Certificate)));
            var value = Prefixed(Prefixed(signedData));
            return (byte[])[.. BitConverter.GetBytes((long)value.Length + 4), .. BitConverter.GetBytes(scheme.Id), .. value];
        })];
        var size = BitConverter.GetBytes((long)pairs.Length + 24);
        byte[] block = [.. size, .. pairs, .. size, .. "APK Sig Block 42"u8];

        var end = zip.Length - 22; // sin comentario
        var directory = BitConverter.ToInt32(zip, end + 16);
        byte[] signed = [.. zip[..directory], .. block, .. zip[directory..]];
        BitConverter.GetBytes(directory + block.Length).CopyTo(signed, end + block.Length + 16);
        return signed;
    }

    private static byte[] Manifest(int code, string name, string package, bool debuggable)
    {
        // Las tres primeras cadenas son atributos de Android: su identificador va en el mapa de recursos
        string[] strings = ["versionCode", "versionName", "debuggable", "package", "manifest", "application", name, package];

        var pool = Chunk(0x0001, 28, w =>
        {
            var data = new MemoryStream();
            var offsets = new List<int>();
            foreach (var text in strings)
            {
                offsets.Add((int)data.Length);
                data.Write(BitConverter.GetBytes((ushort)text.Length));
                data.Write(Encoding.Unicode.GetBytes(text + "\0"));
            }
            w.Write(strings.Length); w.Write(0); w.Write(0); w.Write(28 + strings.Length * 4); w.Write(0);
            foreach (var offset in offsets) w.Write(offset);
            w.Write(data.ToArray());
        });
        var map = Chunk(0x0180, 8, w => { w.Write(0x0101021b); w.Write(0x0101021c); w.Write(0x0101000f); });

        static byte[] Element(int tag, params (int Name, byte Type, int Value)[] attributes) => Chunk(0x0102, 16, w =>
        {
            w.Write(1); w.Write(-1);                   // línea y comentario
            w.Write(-1); w.Write(tag);
            w.Write((ushort)20); w.Write((ushort)20); w.Write((ushort)attributes.Length);
            w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0);
            foreach (var (attribute, type, value) in attributes)
            {
                w.Write(-1); w.Write(attribute); w.Write(-1);
                w.Write((ushort)8); w.Write((byte)0); w.Write(type); w.Write(value);
            }
        });

        var manifest = Element(4, (0, 0x10, code), (1, 0x03, 6), (3, 0x03, 7));
        var application = Element(5, (2, 0x12, debuggable ? -1 : 0));
        return Chunk(0x0003, 8, w => { w.Write(pool); w.Write(map); w.Write(manifest); w.Write(application); });
    }

    private static byte[] Chunk(ushort type, ushort headerSize, Action<BinaryWriter> body)
    {
        var content = new MemoryStream();
        using (var writer = new BinaryWriter(content, Encoding.UTF8, leaveOpen: true)) body(writer);

        var chunk = new MemoryStream();
        using var header = new BinaryWriter(chunk);
        header.Write(type); header.Write(headerSize); header.Write((int)content.Length + 8);
        header.Write(content.ToArray());
        return chunk.ToArray();
    }
}
