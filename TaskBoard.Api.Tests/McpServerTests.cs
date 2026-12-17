using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Mcp;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

/// <summary>La aplicación entera, con SQLite en memoria en vez de SQL Server.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseEnvironment("Testing");
        // Clave de usar y tirar: solo vive mientras corren las pruebas
        builder.UseSetting("Jwt:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_connection));

            using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
            db.Database.EnsureCreated();
        });
    }

    /// <summary>Usuario nuevo con un token que tiene justo esos permisos.</summary>
    public async Task<(int UserId, string Token)> UserWithTokenAsync(params string[] scopes)
    {
        _ = Server; // arranca la aplicación
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User { Email = $"{Guid.NewGuid():N}@test.local", PasswordHash = "x" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var (_, token) = await scope.ServiceProvider.GetRequiredService<ApiTokenService>()
            .CreateAsync(user.Id, "prueba", scopes, 30);
        return (user.Id, token);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}

public class McpServerTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<HttpResponseMessage> PostAsync(string? token, string method, object? args = null, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = args ?? new { } })
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (origin is not null) request.Headers.Add("Origin", origin);
        return await _app.CreateClient().SendAsync(request);
    }

    /// <summary>La respuesta llega como JSON o como un evento SSE ("data: {...}").</summary>
    private static async Task<JsonElement> ResultAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        var data = body.Split('\n').FirstOrDefault(l => l.StartsWith("data: "));
        var root = JsonDocument.Parse(data is null ? body : data[6..]).RootElement;
        Assert.True(root.TryGetProperty("result", out var result), body);
        return result;
    }

    private async Task<(bool IsError, string Text)> CallAsync(string token, string tool, object? args = null)
    {
        var result = await ResultAsync(await PostAsync(token, "tools/call", new { name = tool, arguments = args ?? new { } }));
        var isError = result.TryGetProperty("isError", out var e) && e.GetBoolean();
        return (isError, result.GetProperty("content")[0].GetProperty("text").GetString()!);
    }

    [Fact]
    public async Task Without_a_valid_token_is_401_and_a_foreign_origin_is_403()
    {
        var none = await PostAsync(null, "tools/list");
        Assert.Equal(HttpStatusCode.Unauthorized, none.StatusCode);
        Assert.Equal("Bearer", none.Headers.WwwAuthenticate.Single().Scheme);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync("tb_pat_inventado", "tools/list")).StatusCode);

        var (_, token) = await _app.UserWithTokenAsync(ApiScopes.GymRead);
        var foreign = await PostAsync(token, "tools/list", origin: "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(token, "tools/list", origin: "https://claude.ai")).StatusCode);
    }

    [Fact]
    public async Task A_personal_token_does_not_open_the_rest_api()
    {
        var (_, token) = await _app.UserWithTokenAsync([.. ApiScopes.All]);
        var client = _app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        foreach (var url in new[] { "/api/habits", "/api/tasks", "/api/tokens" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Every_tool_is_listed_with_title_and_declares_a_scope()
    {
        var (_, token) = await _app.UserWithTokenAsync(ApiScopes.GymRead);
        var tools = (await ResultAsync(await PostAsync(token, "tools/list"))).GetProperty("tools").EnumerateArray().ToList();
        var scopes = _app.Services.GetRequiredService<ToolGate>().Scopes;

        Assert.Equal(scopes.Keys.Order(), tools.Select(t => t.GetProperty("name").GetString()!).Order());
        foreach (var tool in tools)
        {
            var name = tool.GetProperty("name").GetString()!;
            var annotations = tool.GetProperty("annotations");
            Assert.False(string.IsNullOrWhiteSpace(tool.TryGetProperty("title", out var title)
                ? title.GetString() : annotations.GetProperty("title").GetString()));
            // Solo las de lectura se anuncian como de solo lectura
            Assert.Equal(scopes[name].EndsWith(":read"), annotations.GetProperty("readOnlyHint").GetBoolean());
            Assert.DoesNotContain("\"user\"", tool.GetProperty("inputSchema").GetRawText());
        }
    }

    [Fact]
    public async Task Missing_scope_is_a_readable_error_and_every_call_is_audited()
    {
        var (userId, token) = await _app.UserWithTokenAsync(ApiScopes.HabitsRead);

        var (isError, text) = await CallAsync(token, "habitos_guardar", new { nombre = "Movilidad" });
        Assert.True(isError);
        Assert.Contains("habits:write", text);
        Assert.False((await CallAsync(token, "habitos_semana")).IsError);

        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(db.Habits.Where(h => h.UserId == userId));
        var log = db.ApiAuditLogs.Where(a => a.ApiToken!.UserId == userId).OrderBy(a => a.Id).ToList();
        Assert.Equal(["habitos_guardar", "habitos_semana"], log.Select(a => a.Tool));
        Assert.Equal([false, true], log.Select(a => a.Success));
    }

    [Fact]
    public async Task Habits_can_be_created_marked_and_read_only_by_their_owner()
    {
        var (_, mine) = await _app.UserWithTokenAsync(ApiScopes.HabitsRead, ApiScopes.HabitsWrite);
        var (_, other) = await _app.UserWithTokenAsync(ApiScopes.HabitsRead);

        Assert.False((await CallAsync(mine, "habitos_guardar", new { nombre = "Inglés", vecesPorSemana = 5 })).IsError);
        Assert.False((await CallAsync(mine, "habitos_marcar", new { habito = "ingles" })).IsError);

        var week = (await CallAsync(mine, "habitos_semana")).Text;
        Assert.Contains("\"marcadoHoy\":true", week);
        Assert.Equal("[]", (await CallAsync(other, "habitos_semana")).Text);
    }

    [Fact]
    public async Task Internal_errors_are_not_shown_to_the_caller()
    {
        var (_, token) = await _app.UserWithTokenAsync(ApiScopes.GymRead);

        var (isError, text) = await CallAsync(token, "gym_entrenos", new { desde = "no-es-fecha", hasta = "tampoco" });

        Assert.True(isError);
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("System.", text);
    }
}
