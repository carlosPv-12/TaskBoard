using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services.Brain;

/// <summary>Estado de la sincronización, compartido por toda la app (una sola a la vez).</summary>
public class BrainSyncState
{
    public SemaphoreSlim Lock { get; } = new(1, 1);
    public DateTime? LastSync { get; set; }
    public DateTime? LastManual { get; set; }
    public bool Failing { get; set; }
}

/// <summary>Pone la caché al día: descarga solo lo que ha cambiado de «sha» y borra lo que ya no existe.</summary>
public partial class BrainSynchronizer(
    AppDbContext context, IGitHubBrainClient github, BrainSyncState state, MadridClock clock)
{
    public const int MaxBytes = 500 * 1024;
    private static readonly string[] Ignored = [".obsidian/", ".claude/", ".trash/", "_privado/", "40-Vida/"];

    public static bool Includes(BrainTreeFile file) =>
        file.Path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
        && file.Path.Length <= 400
        && file.Size <= MaxBytes
        && !Ignored.Any(f => file.Path.StartsWith(f, StringComparison.OrdinalIgnoreCase));

    public async Task SyncAsync(CancellationToken cancellationToken = default)
    {
        await state.Lock.WaitAsync(cancellationToken);
        try
        {
            var tree = await github.GetTreeAsync(cancellationToken);
            var wanted = tree.Files.Where(Includes).ToList();
            var cached = await context.BrainNotes.ToDictionaryAsync(n => n.Path, cancellationToken);
            var now = clock.UtcNow;

            foreach (var file in wanted)
            {
                cached.Remove(file.Path, out var note);
                if (note?.Sha == file.Sha) continue;

                if (note is null) context.BrainNotes.Add(note = new BrainNote { Path = file.Path });
                Fill(note, await github.GetBlobAsync(file.Sha, cancellationToken));
                note.Sha = file.Sha;
                note.UpdatedAt = note.SyncedAt = now;
            }

            // Con el árbol recortado no se sabe qué falta: no se borra nada
            if (!tree.Truncated) context.BrainNotes.RemoveRange(cached.Values);

            await context.SaveChangesAsync(cancellationToken);
            state.LastSync = now;
            state.Failing = false;
        }
        catch
        {
            state.Failing = true;
            throw;
        }
        finally
        {
            state.Lock.Release();
        }
    }

    public static void Fill(BrainNote note, string content)
    {
        var (meta, body) = Frontmatter(content);
        var heading = body.Split('\n').FirstOrDefault(l => l.StartsWith("# "));
        var name = note.Path[(note.Path.LastIndexOf('/') + 1)..^3];
        var title = heading?[2..].Trim() is { Length: > 0 } h ? h : name;
        var slash = note.Path.LastIndexOf('/');

        note.Content = content;
        note.Title = title.Length > 300 ? title[..300] : title;
        note.Folder = slash < 0 ? string.Empty : note.Path[..slash];
        note.Frontmatter = JsonSerializer.Serialize(meta);
        note.Links = JsonSerializer.Serialize(
            WikiLink().Matches(body).Select(m => m.Groups[1].Value.Trim()).Distinct().ToList());
    }

    /// <summary>Encabezado «clave: valor» entre líneas «---», y el resto del texto.</summary>
    public static (Dictionary<string, string> Meta, string Body) Frontmatter(string content)
    {
        var meta = new Dictionary<string, string>();
        var lines = content.Replace("\r\n", "\n").Split('\n');
        if (lines.Length < 2 || lines[0] != "---") return (meta, string.Join('\n', lines));
        var end = Array.IndexOf(lines, "---", 1);
        if (end < 0) return (meta, string.Join('\n', lines));

        foreach (var line in lines[1..end])
        {
            var colon = line.IndexOf(':');
            if (colon > 0 && !char.IsWhiteSpace(line[0])) meta[line[..colon].Trim()] = line[(colon + 1)..].Trim();
        }

        return (meta, string.Join('\n', lines[(end + 1)..]));
    }

    [GeneratedRegex(@"\[\[([^\]\|#]+)")]
    private static partial Regex WikiLink();
}

/// <summary>Sincroniza cada pocos minutos mientras la API esté encendida.</summary>
public class BrainSyncService(
    IServiceScopeFactory scopes, IOptions<BrainOptions> options, ILogger<BrainSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Configured) return;

        var every = TimeSpan.FromMinutes(Math.Max(1, options.Value.SyncMinutes));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<BrainSynchronizer>().SyncAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Sin contenido ni cabeceras: el mensaje de HttpClient solo lleva el código de estado
                logger.LogWarning("No se pudo sincronizar el cerebro: {Message}", ex.Message);
            }

            try { await Task.Delay(every, stoppingToken); }
            catch (OperationCanceledException) { return; }
        } while (!stoppingToken.IsCancellationRequested);
    }
}
