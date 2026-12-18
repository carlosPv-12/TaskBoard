using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services.Brain;

/// <summary>Lectura de la caché de notas. Nada de aquí puede fallar por el formato de una nota.</summary>
public partial class BrainQueryService(AppDbContext context, MadridClock clock)
{
    public const int MaxResults = 20;
    public const string NowPath = "01-Estado/Ahora.md";
    public const string QuestionsPath = "01-Estado/Para-Carlos.md";
    public const string LogPath = "01-Estado/Bitacora.md";
    public const string MilestonesPath = "10-Plan-2027/Hitos.md";
    public const string CapturesFolder = "00-Bandeja/Capturas";
    public const string DeloadPath = "10-Plan-2027/Semanas-de-descarga.md";
    /// <summary>Con cuántos días de antelación avisa el widget de una semana de descarga.</summary>
    public const int DeloadNoticeDays = 14;

    private static readonly string[] Months =
        ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

    /// <summary>La semana de descarga de hoy o la próxima que empiece pronto; null si no hay ninguna a la vista.</summary>
    public async Task<DeloadWeekDto?> DeloadAsync()
    {
        var content = await context.BrainNotes.AsNoTracking()
            .Where(n => n.Path == DeloadPath)
            .Select(n => n.Content)
            .FirstOrDefaultAsync();
        return Deload(content, clock.Today);
    }

    /// <summary>
    /// Lee la lista «descargas» del encabezado: líneas «- { inicio: 2027-03-01, fin: 2027-03-05 }».
    /// Las líneas mal escritas se saltan; nunca falla por el formato de la nota.
    /// </summary>
    public static DeloadWeekDto? Deload(string? content, DateOnly today)
    {
        if (string.IsNullOrEmpty(content)) return null;
        var lines = content.Replace("\r\n", "\n").Split('\n');
        if (lines.Length < 2 || lines[0].Trim() != "---") return null;
        var end = Array.FindIndex(lines, 1, l => l.Trim() == "---");
        if (end < 0) return null;

        var weeks = new List<(DateOnly Start, DateOnly End)>();
        foreach (var line in lines[1..end])
        {
            var match = DeloadLine().Match(line);
            if (match.Success
                && DateOnly.TryParseExact(match.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
                && DateOnly.TryParseExact(match.Groups[2].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to)
                && to >= from)
                weeks.Add((from, to));
        }

        foreach (var (start, finish) in weeks.OrderBy(w => w.Start))
        {
            if (finish < today) continue;
            var days = Math.Max(0, start.DayNumber - today.DayNumber);
            if (days > DeloadNoticeDays) return null;
            return new(start, finish, today >= start, days);
        }

        return null;
    }

    [GeneratedRegex(@"inicio:\s*(\d{4}-\d{2}-\d{2})\s*,\s*fin:\s*(\d{4}-\d{2}-\d{2})")]
    private static partial Regex DeloadLine();

    /// <summary>
    /// Una captura sin procesar: un archivo directo de la bandeja (no de «procesadas/», que es otra carpeta)
    /// con «estado: pendiente» en el encabezado. El README de la carpeta no es una captura.
    /// </summary>
    public static bool IsPendingCapture(string path, string content)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        if (name.Equals("README.md", StringComparison.OrdinalIgnoreCase)) return false;
        var (meta, _) = BrainSynchronizer.Frontmatter(content);
        return meta.TryGetValue("estado", out var state)
            && state.Trim('"', '\'', ' ').Equals("pendiente", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>La ruta limpia, o null si intenta salirse (.., /, \ o codificaciones).</summary>
    public static string? SafePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 400) return null;
        if (path.Contains('\\') || path.Contains('%') || path.StartsWith('/') || path.Contains('\0')) return null;
        return path.Split('/').Any(part => part is "" or "." or "..") ? null : path;
    }

    public async Task<BrainNote?> GetNoteAsync(string? path)
    {
        var safe = SafePath(path);
        if (safe is null) return null;
        var note = await context.BrainNotes.AsNoTracking().FirstOrDefaultAsync(n => n.Path == safe);
        // SQL Server compara sin distinguir mayúsculas; la ruta de Git sí las distingue
        return note?.Path == safe ? note : null;
    }

    public async Task<List<BrainNoteRefDto>> ListAsync(string? folder)
    {
        var wanted = folder?.Trim().Trim('/');
        var notes = await context.BrainNotes.AsNoTracking()
            .Select(n => new BrainNoteRefDto(n.Path, n.Title, n.Folder))
            .ToListAsync();
        return notes
            .Where(n => string.IsNullOrEmpty(wanted) || n.Folder == wanted || n.Folder.StartsWith(wanted + "/"))
            .OrderBy(n => n.Path, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Todas las palabras, sin tildes ni mayúsculas. Título ×3, ruta ×2, contenido ×1.</summary>
    public async Task<List<BrainSearchResultDto>> SearchAsync(string? query)
    {
        var words = Fold(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().Take(8).ToList();
        if (words.Count == 0) return [];

        var notes = await context.BrainNotes.AsNoTracking().ToListAsync();
        return notes
            .Select(n =>
            {
                var title = Fold(n.Title);
                var path = Fold(n.Path);
                var content = Fold(n.Content);
                var score = 0;
                foreach (var word in words)
                {
                    var found = (title.Contains(word) ? 3 : 0) + (path.Contains(word) ? 2 : 0) + (content.Contains(word) ? 1 : 0);
                    if (found == 0) return null;
                    score += found;
                }

                var at = words.Select(w => content.IndexOf(w, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
                return new { Score = score, Result = new BrainSearchResultDto(n.Path, n.Title, n.Folder, Snippet(n.Content, at)) };
            })
            .Where(x => x is not null)
            .OrderByDescending(x => x!.Score).ThenBy(x => x!.Result.Path, StringComparer.Ordinal)
            .Take(MaxResults)
            .Select(x => x!.Result)
            .ToList();
    }

    public async Task<BrainStatusDto> GetStatusAsync()
    {
        var wanted = new[] { NowPath, QuestionsPath, LogPath, MilestonesPath };
        var notes = await context.BrainNotes.AsNoTracking()
            .Where(n => wanted.Contains(n.Path))
            .ToDictionaryAsync(n => n.Path, n => BrainSynchronizer.Frontmatter(n.Content).Body.Trim());
        var inbox = await context.BrainNotes.AsNoTracking()
            .Where(n => n.Folder == CapturesFolder)
            .Select(n => new { n.Path, n.Content })
            .ToListAsync();
        var pending = inbox.Count(n => IsPendingCapture(n.Path, n.Content));

        var now = notes.GetValueOrDefault(NowPath);
        var log = LastEntry(notes.GetValueOrDefault(LogPath));

        return new(
            now,
            Questions(notes.GetValueOrDefault(QuestionsPath)),
            log,
            Milestones(notes.GetValueOrDefault(MilestonesPath), clock.Today),
            pending,
            await ResolveLinksAsync(WikiTargets().Matches($"{now}\n{log}").Select(m => m.Groups[1].Value.Trim())));
    }

    /// <summary>Los [[enlaces]] de Obsidian apuntan por nombre o por ruta.</summary>
    public async Task<List<BrainNoteRefDto>> ResolveLinksAsync(IEnumerable<string> targets)
    {
        var all = await ListAsync(null);
        return targets.Distinct()
            .Select(target => all.FirstOrDefault(n =>
                n.Path.Equals(target + ".md", StringComparison.OrdinalIgnoreCase)
                || n.Path.EndsWith("/" + target + ".md", StringComparison.OrdinalIgnoreCase)) is { } found
                    ? found with { Title = target }
                    : null)
            .OfType<BrainNoteRefDto>()
            .ToList();
    }

    /// <summary>Las casillas sin marcar.</summary>
    public static List<string> Questions(string? body) =>
        (body ?? "").Split('\n')
            .Select(l => OpenBox().Match(l))
            .Where(m => m.Success)
            .Select(m => m.Groups[1].Value.Trim())
            .Take(20)
            .ToList();

    /// <summary>La sección «## » con la fecha más reciente; sin fechas, la última.</summary>
    public static string? LastEntry(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        var sections = SectionStart().Split(body).Where(s => s.StartsWith("## ")).Select(s => s.Trim()).ToList();
        if (sections.Count == 0) return body;

        var dated = sections
            .Select(s => (Text: s, Date: FindDate(s.Split('\n')[0])))
            .Where(s => s.Date is not null)
            .OrderByDescending(s => s.Date)
            .ToList();
        return dated.Count > 0 ? dated[0].Text : sections[^1];
    }

    /// <summary>
    /// Líneas con fecha de hoy en adelante y sin marcar (lista o fila de tabla). En una tabla, las filas
    /// sin año («4-6 mar») toman el de la anterior, o el siguiente si el mes vuelve atrás.
    /// </summary>
    public static List<BrainMilestoneDto> Milestones(string? body, DateOnly today)
    {
        var result = new List<BrainMilestoneDto>();
        DateOnly? previous = null;
        foreach (var line in (body ?? "").Split('\n'))
        {
            if (line.StartsWith('#') || DoneBox().IsMatch(line)) continue;

            var row = line.TrimStart().StartsWith('|');
            var cells = row ? line.Trim().Trim('|').Split('|') : [];
            var date = FindDate(line) ?? (row && previous is { } p ? ShortDate(cells[0], p) : null);
            if (date is not { } found) continue;
            previous = found;
            if (found < today) continue;

            // En una tabla, el hito es la primera columna que no es la fecha
            var text = row
                ? cells.FirstOrDefault(c => FindDate(c) is null && !DayAndMonth().IsMatch(c) && c.Trim().Length > 0) ?? ""
                : ListMarker().Replace(DateText().Replace(line, ""), "");
            text = Spaces().Replace(text.Replace("**", "").Replace("[[", "").Replace("]]", ""), " ")
                .Trim(' ', '-', '—', '–', ':', '·', '(', ')');
            if (text.Length > 0) result.Add(new(text, found, found.DayNumber - today.DayNumber));
        }

        return result.OrderBy(m => m.Date).Take(5).ToList();
    }

    /// <summary>«19 mar» o «4-6 mar», con el año deducido de la fila anterior.</summary>
    private static DateOnly? ShortDate(string cell, DateOnly previous)
    {
        var match = DayAndMonth().Match(cell);
        if (!match.Success) return null;
        var month = Array.IndexOf(Months, match.Groups["month"].Value.ToLowerInvariant()) + 1;
        var day = int.Parse(match.Groups["day"].Value);
        var year = month < previous.Month ? previous.Year + 1 : previous.Year;
        return day >= 1 && day <= DateTime.DaysInMonth(year, month) ? new DateOnly(year, month, day) : null;
    }

    /// <summary>«2027-02-28» o «28 feb 2027».</summary>
    private static DateOnly? FindDate(string line)
    {
        var match = DateText().Match(line);
        if (!match.Success) return null;
        if (DateOnly.TryParseExact(match.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso))
            return iso;

        var month = Array.IndexOf(Months, match.Groups["month"].Value.ToLowerInvariant()[..3]) + 1;
        var day = int.Parse(match.Groups["day"].Value);
        var year = int.Parse(match.Groups["year"].Value);
        return month > 0 && year is > 1999 and < 2200 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new DateOnly(year, month, day)
            : null;
    }

    /// <summary>Minúsculas y sin tildes, letra a letra para que las posiciones no cambien.</summary>
    private static string Fold(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (var i = 0; i < source.Length; i++)
        {
            var c = char.ToLowerInvariant(source[i]);
            span[i] = c switch
            {
                'á' or 'à' or 'ä' => 'a',
                'é' or 'è' or 'ë' => 'e',
                'í' or 'ì' or 'ï' => 'i',
                'ó' or 'ò' or 'ö' => 'o',
                'ú' or 'ù' or 'ü' => 'u',
                'ñ' => 'n',
                '\n' or '\r' or '\t' => ' ',
                _ => c
            };
        }
    });

    private static string Snippet(string content, int at)
    {
        var start = Math.Max(0, at - 80);
        var length = Math.Min(200, content.Length - start);
        var text = Spaces().Replace(content.Substring(start, length), " ").Trim();
        return (start > 0 ? "…" : "") + text + (start + length < content.Length ? "…" : "");
    }

    [GeneratedRegex(@"\[\[([^\]\|#]+)")]
    private static partial Regex WikiTargets();

    [GeneratedRegex(@"^\s*[-*]\s+\[ \]\s+(.+)$")]
    private static partial Regex OpenBox();

    [GeneratedRegex(@"^\s*[-*]\s+\[[xX]\]")]
    private static partial Regex DoneBox();

    [GeneratedRegex(@"(?m)^(?=## )")]
    private static partial Regex SectionStart();

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}|(?<day>\d{1,2})\s+(?:de\s+)?(?<month>(?:ene|feb|mar|abr|may|jun|jul|ago|sep|oct|nov|dic)[a-z]*)\.?\s+(?:de\s+)?(?<year>\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex DateText();

    [GeneratedRegex(@"(?<day>\d{1,2})(?:\s*-\s*\d{1,2})?\s+(?<month>ene|feb|mar|abr|may|jun|jul|ago|sep|oct|nov|dic)", RegexOptions.IgnoreCase)]
    private static partial Regex DayAndMonth();

    [GeneratedRegex(@"^\s*(?:[-*]|\d+\.)\s+(?:\[ \]\s+)?")]
    private static partial Regex ListMarker();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
