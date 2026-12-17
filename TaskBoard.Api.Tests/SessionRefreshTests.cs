using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

/// <summary>Renovación de la sesión: respuesta perdida frente a robo (ADR 0004).</summary>
public sealed class SessionRefreshTests : IDisposable
{
    private const string Web = "web-11111111-2222-3333";
    private const string Phone = "apk-44444444-5555-6666";

    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_lost_response_is_recovered_on_the_same_device()
    {
        var first = await RegisterAsync(Web);
        var phone = await LoginAsync(first.Email, Phone);
        var lost = (await RefreshAsync(first.RefreshToken, Web)).Session!;
        await AgeAsync(first.RefreshToken, TimeSpan.FromDays(2));

        var (status, recovered) = await RefreshAsync(first.RefreshToken, Web);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(recovered!.RefreshToken, Web)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(phone.RefreshToken, Phone)).Status);
        var entry = Assert.Single(await EventsAsync());
        Assert.Equal((SecurityEventTypes.Recovered, "web-1111"), (entry.Type, entry.Device));

        // El sustituto que se dio por perdido ya no vale: si alguien lo presenta, se cierra todo
        await RefreshAsync(lost.RefreshToken, Web);
        await AssertAllClosedAsync();
    }

    [Fact]
    public async Task Two_tabs_renewing_with_the_same_token_keep_the_session()
    {
        var first = await RegisterAsync(Web);
        await RefreshAsync(first.RefreshToken, Web);

        var (status, second) = await RefreshAsync(first.RefreshToken, Web);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(1, await ActiveAsync());
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(second!.RefreshToken, Web)).Status);
    }

    [Theory]
    [InlineData(Phone)]
    [InlineData(null)]
    public async Task An_old_token_from_another_device_closes_everything(string? thief)
    {
        var first = await RegisterAsync(Web);
        await RefreshAsync(first.RefreshToken, Web);

        // Sin esperar el margen: otro dispositivo no es «otra pestaña»
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken, thief)).Status);
        await AssertAllClosedAsync();
    }

    [Fact]
    public async Task A_replacement_that_was_already_used_closes_everything()
    {
        var first = await RegisterAsync(Web);
        var second = (await RefreshAsync(first.RefreshToken, Web)).Session!;
        await RefreshAsync(second.RefreshToken, Web);
        await AgeAsync(first.RefreshToken, TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken, Web)).Status);
        await AssertAllClosedAsync();
    }

    [Fact]
    public async Task After_seven_days_a_lost_response_is_no_longer_forgiven()
    {
        var first = await RegisterAsync(Web);
        await RefreshAsync(first.RefreshToken, Web);
        await AgeAsync(first.RefreshToken, TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken, Web)).Status);
        await AssertAllClosedAsync();
    }

    [Fact]
    public async Task A_current_token_only_works_on_its_own_device()
    {
        var first = await RegisterAsync(Web);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken, Phone)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(first.RefreshToken, Web)).Status);
        Assert.Contains(await EventsAsync(), e => e.Type == SecurityEventTypes.OtherDevice);
    }

    [Fact]
    public async Task A_session_from_before_the_device_id_gets_bound_on_its_next_renewal()
    {
        var old = await RegisterAsync(null);

        var bound = (await RefreshAsync(old.RefreshToken, Web)).Session!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(bound.RefreshToken, Phone)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(bound.RefreshToken, Web)).Status);
    }

    [Fact]
    public async Task Closing_one_device_does_not_close_the_others_even_if_it_comes_back()
    {
        var web = await RegisterAsync(Web);
        var phone = await LoginAsync(web.Email, Phone);
        var rotated = (await RefreshAsync(phone.RefreshToken, Phone)).Session!;

        var list = await SessionsAsync(web.Token, Web);
        Assert.Equal(2, list.Devices.Count);
        var other = list.Devices.Single(d => !d.Current);
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(HttpMethod.Delete, $"/api/sessions/{other.Id}", web.Token, Web)).StatusCode);

        // El móvil vuelve con cualquiera de sus tokens: 401 y nada más
        await AgeAsync(phone.RefreshToken, TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken, Phone)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(rotated.RefreshToken, Phone)).Status);
        Assert.Single((await SessionsAsync(web.Token, Web)).Devices);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(web.RefreshToken, Web)).Status);
    }

    [Fact]
    public async Task Close_all_and_other_users_sessions()
    {
        var mine = await RegisterAsync(Web);
        var stranger = await RegisterAsync(Phone);
        var theirs = (await SessionsAsync(stranger.Token, Phone)).Devices.Single();

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Delete, $"/api/sessions/{theirs.Id}", mine.Token, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(HttpMethod.Post, "/api/sessions/close-all", mine.Token, Web)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(mine.RefreshToken, Web)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(stranger.RefreshToken, Phone)).Status);
    }

    [Fact]
    public async Task After_changing_the_password_an_old_device_cannot_close_the_new_session()
    {
        var web = await RegisterAsync(Web, "Contraseña-1");
        var phone = await LoginAsync(web.Email, Phone, "Contraseña-1");

        var changed = await SendAsync(HttpMethod.Post, "/api/auth/change-password", web.Token, Web,
            new { currentPassword = "Contraseña-1", newPassword = "Contraseña-2" });
        var fresh = (await changed.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        await AgeAsync(phone.RefreshToken, TimeSpan.FromMinutes(5));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken, Phone)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(fresh.RefreshToken, Web)).Status);
    }

    // ── Ayudas ──────────────────────────────────────────

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string? accessToken, string? device, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (accessToken is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (device is not null) request.Headers.Add(SessionInfo.DeviceHeader, device);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _app.CreateClient().SendAsync(request);
    }

    private async Task<AuthResponseDto> RegisterAsync(string? device, string password = "Prueba12345")
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/register", null, device,
            new { email = $"{Guid.NewGuid():N}@test.local", password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private async Task<AuthResponseDto> LoginAsync(string email, string device, string password = "Prueba12345")
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login", null, device, new { email, password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private async Task<(HttpStatusCode Status, AuthResponseDto? Session)> RefreshAsync(string token, string? device)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/refresh", null, device, new { refreshToken = token });
        return (response.StatusCode,
            response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<AuthResponseDto>() : null);
    }

    private async Task<SessionsDto> SessionsAsync(string accessToken, string device) =>
        (await (await SendAsync(HttpMethod.Get, "/api/sessions", accessToken, device)).Content
            .ReadFromJsonAsync<SessionsDto>())!;

    private async Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Como si el token se hubiera rotado hace ese tiempo.</summary>
    private Task<int> AgeAsync(string token, TimeSpan age)
    {
        var hash = TokenService.HashToken(token);
        DateTime? at = DateTime.UtcNow - age;
        return DbAsync(db => db.RefreshTokens.Where(r => r.TokenHash == hash && r.RevokedAt != null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, at)));
    }

    private Task<int> ActiveAsync() => DbAsync(db => db.RefreshTokens.CountAsync(r => r.RevokedAt == null));

    private Task<List<SecurityEvent>> EventsAsync() => DbAsync(db => db.SecurityEvents.OrderBy(e => e.Id).ToListAsync());

    private async Task AssertAllClosedAsync()
    {
        Assert.Equal(0, await ActiveAsync());
        Assert.Contains(await EventsAsync(), e => e.Type == SecurityEventTypes.Reuse);
    }
}
