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

public sealed class McpClientHelper(ApiFactory app)
{
    public async Task<HttpResponseMessage> PostAsync(string? token, string method, object? args = null, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = args ?? new { } })
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (origin is not null) request.Headers.Add("Origin", origin);
        return await app.CreateClient().SendAsync(request);
    }

    /// <summary>La respuesta llega como JSON o como un evento SSE ("data: {...}").</summary>
    public static async Task<JsonElement> ResultAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        var data = body.Split('\n').FirstOrDefault(l => l.StartsWith("data: "));
        var root = JsonDocument.Parse(data is null ? body : data[6..]).RootElement;
        Assert.True(root.TryGetProperty("result", out var result), body);
        return result;
    }

    public async Task<(bool IsError, string Text)> CallAsync(string token, string tool, object? args = null)
    {
        var result = await ResultAsync(await PostAsync(token, "tools/call", new { name = tool, arguments = args ?? new { } }));
        var isError = result.TryGetProperty("isError", out var e) && e.GetBoolean();
        return (isError, result.GetProperty("content")[0].GetProperty("text").GetString()!);
    }
}

public class McpServerTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    private Task<HttpResponseMessage> PostAsync(string? token, string method, object? args = null, string? origin = null) =>
        new McpClientHelper(_app).PostAsync(token, method, args, origin);

    private Task<(bool IsError, string Text)> CallAsync(string token, string tool, object? args = null) =>
        new McpClientHelper(_app).CallAsync(token, tool, args);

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
        var tools = (await McpClientHelper.ResultAsync(await PostAsync(token, "tools/list"))).GetProperty("tools").EnumerateArray().ToList();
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

    /// <summary>El permiso de cada herramienta, fijado a mano: cambiarlo tiene que ser a propósito.</summary>
    private static readonly Dictionary<string, string[]> ToolsByScope = new()
    {
        [ApiScopes.BrainRead] = ["cerebro_estado", "cerebro_buscar", "cerebro_leer", "cerebro_listar"],
        [ApiScopes.BrainWrite] = ["cerebro_capturar"],
        ["day:read"] = ["dia_obtener"],
        ["day:write"] = ["dia_planificar", "dia_bloque_actualizar", "dia_bloque_completar"],
        ["gym:read"] = ["gym_resumen", "gym_entrenos", "gym_progreso_ejercicio", "gym_ejercicios_listar", "cuerpo_resumen"],
        ["habits:read"] = ["habitos_semana"],
        ["habits:write"] = ["habitos_marcar", "habitos_guardar"],
        ["tasks:read"] = ["tareas_listar", "areas_listar", "tiempo_resumen"],
        ["tasks:write"] = ["tareas_guardar", "tareas_progreso", "areas_objetivos"],
        ["time:write"] = ["tiempo_empezar", "tiempo_parar", "tiempo_registrar"]
    };

    [Fact]
    public async Task Each_tool_asks_for_its_own_scope_and_refuses_a_token_without_it()
    {
        var expected = ToolsByScope.SelectMany(g => g.Value.Select(tool => (Tool: tool, Scope: g.Key))).ToList();
        var scopes = _app.Services.GetRequiredService<ToolGate>().Scopes;
        Assert.Equal(expected.OrderBy(e => e.Tool).Select(e => $"{e.Tool} {e.Scope}"),
            scopes.OrderBy(s => s.Key).Select(s => $"{s.Key} {s.Value}"));

        var (_, reader) = await _app.UserWithTokenAsync(ApiScopes.HabitsRead);
        var (_, other) = await _app.UserWithTokenAsync(ApiScopes.GymRead);
        foreach (var (tool, scope) in expected)
        {
            var (isError, text) = await CallAsync(scope == ApiScopes.HabitsRead ? other : reader, tool);
            Assert.True(isError, tool);
            Assert.Contains(scope, text);
        }
    }

    [Fact]
    public async Task A_brain_token_of_another_account_reads_nothing()
    {
        var (_, token) = await _app.UserWithTokenAsync(ApiScopes.BrainRead);
        var (isError, text) = await CallAsync(token, "cerebro_estado");
        Assert.True(isError);
        Assert.Contains("no está conectado", text);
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

public class McpTaskToolTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Saving_twice_with_the_same_key_updates_instead_of_duplicating()
    {
        var (userId, token) = await _app.UserWithTokenAsync(ApiScopes.TasksRead, ApiScopes.TasksWrite);
        var mcp = new McpClientHelper(_app);

        var first = await mcp.CallAsync(token, "tareas_guardar", new
        {
            externalKey = "plan:cs50p", titulo = "CS50P", tipo = "curso", area = "programacion",
            subtareas = new[] { new { titulo = "Semana 0" }, new { titulo = "Semana 1" } }
        });
        Assert.False(first.IsError, first.Text);

        var second = await mcp.CallAsync(token, "tareas_guardar",
            new { externalKey = "plan:cs50p", subtareas = new[] { new { titulo = "semana 0" } } });
        Assert.False(second.IsError, second.Text);
        var progress = await mcp.CallAsync(token, "tareas_progreso",
            new { externalKey = "plan:cs50p", subtareaHecha = "Semana 0" });
        Assert.Contains("\"porcentaje\":50", progress.Text);

        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(3, db.Tasks.Count(t => t.UserId == userId));
        Assert.Equal(8, db.Areas.Count(a => a.UserId == userId));
    }
}

public class McpDayToolTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_day_can_be_planned_read_back_and_completed()
    {
        var (_, token) = await _app.UserWithTokenAsync(ApiScopes.DayRead, ApiScopes.DayWrite);
        var mcp = new McpClientHelper(_app);

        var planned = await mcp.CallAsync(token, "dia_planificar", new
        {
            fecha = "2026-12-17",
            nota = "Nivel normal",
            bloques = new[]
            {
                new { inicio = "9:00", fin = "11:30", titulo = "PortSwigger", tipo = "estudio", area = "ciberseguridad" },
                new { inicio = "11:30", fin = "12:00", titulo = "Pausa", tipo = "descanso", area = (string?)null! }
            }
        });
        Assert.False(planned.IsError, planned.Text);

        var read = await mcp.CallAsync(token, "dia_obtener", new { fecha = "2026-12-17" });
        Assert.Contains("\"minutosPrevistos\":150", read.Text);

        using var scope = _app.Services.CreateScope();
        var id = scope.ServiceProvider.GetRequiredService<AppDbContext>().DayBlocks.OrderBy(b => b.Start).First().Id;
        var done = await mcp.CallAsync(token, "dia_bloque_completar", new { id, estado = "hecho" });
        Assert.False(done.IsError, done.Text);

        var again = await mcp.CallAsync(token, "dia_planificar", new { fecha = "2026-12-17", bloques = Array.Empty<object>() });
        Assert.True(again.IsError);
        Assert.Contains("reemplazar", again.Text);
    }
}
