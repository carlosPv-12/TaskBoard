using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using TaskBoard.Api.Controllers;

namespace TaskBoard.Api.Tests;

public sealed class AppVersionTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Without_configuration_no_version_is_announced_and_no_session_is_needed()
    {
        var version = await _app.CreateClient().GetFromJsonAsync<AppVersionDto>("/api/app/version");

        Assert.Equal(new AppVersionDto(0, "", AppController.DefaultUrl), version);
    }

    [Theory]
    [InlineData("7", 7)]
    [InlineData("siete", 0)]
    [InlineData("-1", 0)]
    public async Task The_announced_version_comes_from_configuration(string configured, int expected)
    {
        using var app = _app.WithWebHostBuilder(b =>
        {
            b.UseSetting("App:Release:VersionCode", configured);
            b.UseSetting("App:Release:VersionName", "1.6");
        });

        var version = await app.CreateClient().GetFromJsonAsync<AppVersionDto>("/api/app/version");

        Assert.Equal((expected, "1.6"), (version!.VersionCode, version.VersionName));
    }
}
