using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services.Brain;

/// <summary>GitHub no ha aceptado la captura: la app la guarda en su cola y reintenta.</summary>
public class BrainUnavailableException(string message) : Exception(message);

/// <summary>Cada captura es un archivo nuevo. Nunca se edita nada del cerebro.</summary>
public partial class BrainCaptureService(AppDbContext context, IGitHubBrainClient github, MadridClock clock)
{
    public const int MaxText = 5000;
    public static readonly string[] Types = ["idea", "nota-para-claude", "aprendi", "enlace", "tarea", "gasto"];

    public async Task<BrainCaptureDto> CaptureAsync(
        int userId, string? text, string? type, string? link, string source, string? clientId = null,
        CancellationToken cancellationToken = default)
    {
        text = text?.Trim() ?? "";
        type = string.IsNullOrWhiteSpace(type) ? "idea" : type.Trim().ToLowerInvariant();
        link = string.IsNullOrWhiteSpace(link) ? null : link.Trim();
        if (!Types.Contains(type)) throw new RuleException($"Ese tipo no existe. Usa: {string.Join(", ", Types)}.");
        if (text.Length == 0 && link is null) throw new RuleException("Escribe algo.");
        if (text.Length > MaxText) throw new RuleException($"Como mucho {MaxText} letras por captura.");
        if (link is not null && (link.Length > 2000 || !Uri.TryCreate(link, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")))
            throw new RuleException("El enlace tiene que empezar por http:// o https://.");
        if (clientId?.Length > 40) throw new RuleException("Identificador no válido.");

        if (clientId is not null && await context.BrainCaptures.AsNoTracking()
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ClientId == clientId, cancellationToken) is { } sent)
            return await ToDtoAsync(sent);

        var now = clock.Now;
        var offset = new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Unspecified), MadridClock.Zone.GetUtcOffset(now));
        var content = $"""
            ---
            tipo: {type}
            origen: {source}
            fecha: {offset:yyyy-MM-ddTHH:mm:sszzz}
            estado: pendiente
            ---
            {text}

            """.Replace("\r\n", "\n");
        if (link is not null) content += $"\n{link}\n";

        var slug = Slug(text.Length > 0 ? text : type);
        var firstLine = (text.Length > 0 ? text : link!).Split('\n')[0];
        var message = $"captura({type}): {(firstLine.Length > 50 ? firstLine[..50] : firstLine)}";

        string? path = null;
        try
        {
            // Dos capturas iguales en el mismo minuto: se numera la segunda
            for (var n = 1; n <= 5 && path is null; n++)
            {
                var candidate = $"{BrainQueryService.CapturesFolder}/{now:yyyy-MM-dd-HHmm}-{slug}{(n == 1 ? "" : $"-{n}")}.md";
                if (await github.CreateFileAsync(candidate, content, message, cancellationToken)) path = candidate;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new BrainUnavailableException("No se ha podido guardar en GitHub. Se puede reintentar.");
        }

        var capture = new BrainCapture
        {
            UserId = userId,
            ClientId = clientId,
            Path = path ?? throw new BrainUnavailableException("No se ha podido crear el archivo de la captura."),
            Type = type,
            Text = text,
            Link = link,
            Source = source,
            CreatedAt = clock.UtcNow
        };
        context.BrainCaptures.Add(capture);
        await context.SaveChangesAsync(cancellationToken);
        return Map(capture, pending: true);
    }

    /// <summary>Las últimas 30: «pendiente» mientras sigan en la bandeja.</summary>
    public async Task<List<BrainCaptureDto>> ListAsync(int userId)
    {
        var captures = await context.BrainCaptures.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .Take(30)
            .ToListAsync();
        var paths = captures.Select(c => c.Path).ToList();
        var inbox = await context.BrainNotes.AsNoTracking()
            .Where(n => paths.Contains(n.Path))
            .Select(n => n.Path)
            .ToListAsync();
        // Recién creada y aún sin sincronizar, también está pendiente
        var lastSync = await context.BrainNotes.MaxAsync(n => (DateTime?)n.SyncedAt);
        return captures
            .Select(c => Map(c, inbox.Contains(c.Path) || lastSync is null || c.CreatedAt > lastSync))
            .ToList();
    }

    private async Task<BrainCaptureDto> ToDtoAsync(BrainCapture capture) =>
        Map(capture, await context.BrainNotes.AnyAsync(n => n.Path == capture.Path));

    private static BrainCaptureDto Map(BrainCapture c, bool pending) =>
        new(c.Id, c.Type, c.Text, c.Link, c.CreatedAt, pending);

    /// <summary>Como mucho 5 palabras, sin tildes ni signos.</summary>
    public static string Slug(string text)
    {
        var words = NotWord().Split(ExerciseClassifier.Normalize(text).ToLowerInvariant())
            .Where(w => w.Length > 0)
            .Take(5);
        var slug = string.Join('-', words);
        if (slug.Length > 60) slug = slug[..60].TrimEnd('-');
        return slug.Length == 0 ? "captura" : slug;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotWord();
}
