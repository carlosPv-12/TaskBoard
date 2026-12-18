using Microsoft.Extensions.Options;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;
using TaskBoard.Api.Services.Brain;

namespace TaskBoard.Api.Tests;

/// <summary>Un repositorio en memoria.</summary>
public sealed class FakeGitHub : IGitHubBrainClient
{
    public Dictionary<string, string> Files { get; } = [];
    public List<string> Downloads { get; } = [];
    public bool Down { get; set; }

    private static string Sha(string content) =>
        Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(content)));

    public Task<BrainTree> GetTreeAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new BrainTree(Files.Select(f => new BrainTreeFile(f.Key, Sha(f.Value), f.Value.Length)).ToList(), false));

    public Task<string> GetBlobAsync(string sha, CancellationToken cancellationToken = default)
    {
        Downloads.Add(sha);
        return Task.FromResult(Files.Values.First(v => Sha(v) == sha));
    }

    public Task<bool> CreateFileAsync(string path, string content, string message, CancellationToken cancellationToken = default)
    {
        if (Down) throw new HttpRequestException("caído");
        return Task.FromResult(Files.TryAdd(path, content));
    }
}

public class BrainTests : IDisposable
{
    private readonly FakeTime _time = new(new DateTime(2026, 12, 17, 11, 45, 0));
    private readonly TestDb _db = new();
    private readonly FakeGitHub _github = new();
    private readonly BrainSyncState _state = new();

    public void Dispose() => _db.Dispose();

    private MadridClock Clock => new(_time);
    private BrainQueryService Query() => new(_db.Context(), Clock);
    private BrainCaptureService Captures() => new(_db.Context(), _github, Clock);
    private Task SyncAsync() => new BrainSynchronizer(_db.Context(), _github, _state, Clock).SyncAsync();

    [Fact]
    public async Task Sync_downloads_only_changes_and_removes_what_is_gone()
    {
        _github.Files["a.md"] = "# Alfa\nver [[b|la otra]]";
        _github.Files["x/b.md"] = "---\ntipo: nota\n---\ntexto";
        _github.Files[".obsidian/c.md"] = "no";
        _github.Files["foto.png"] = "no";
        await SyncAsync();

        var notes = _db.Context().BrainNotes.OrderBy(n => n.Path).ToList();
        Assert.Equal(["a.md", "x/b.md"], notes.Select(n => n.Path));
        Assert.Equal(("Alfa", "b"), (notes[0].Title, notes[1].Title));
        Assert.Equal("[\"b\"]", notes[0].Links);
        Assert.Contains("nota", notes[1].Frontmatter);

        _github.Downloads.Clear();
        _github.Files["a.md"] = "# Alfa 2";
        _github.Files.Remove("x/b.md");
        await SyncAsync();

        Assert.Single(_github.Downloads);
        Assert.Equal("Alfa 2", Assert.Single(_db.Context().BrainNotes).Title);
    }

    [Theory]
    [InlineData("../secreto.md")]
    [InlineData("a/../../b.md")]
    [InlineData("/etc/passwd")]
    [InlineData("a\\..\\b.md")]
    [InlineData("%2e%2e/b.md")]
    [InlineData("a//b.md")]
    [InlineData("")]
    public async Task Paths_that_try_to_escape_are_rejected(string path)
    {
        Assert.Null(BrainQueryService.SafePath(path));
        Assert.Null(await Query().GetNoteAsync(path));
    }

    [Fact]
    public async Task Search_ignores_accents_and_ranks_the_title_first()
    {
        _github.Files["uno.md"] = "# Criptografía\ncosas";
        _github.Files["dos.md"] = "# Redes\nun repaso de criptografia simétrica";
        await SyncAsync();

        var results = await Query().SearchAsync("CRIPTOGRAFIA");

        Assert.Equal(["uno.md", "dos.md"], results.Select(r => r.Path));
        Assert.Contains("simétrica", results[1].Snippet);
        Assert.Empty(await Query().SearchAsync("criptografía zzz"));
    }

    [Fact]
    public async Task Status_reads_questions_log_and_milestones_and_never_fails()
    {
        _github.Files[BrainQueryService.NowPath] = "# Ahora\nSemana 1";
        _github.Files[BrainQueryService.QuestionsPath] = "- [ ] ¿Qué examen antes?\n- [x] hecha";
        _github.Files[BrainQueryService.LogPath] = "# Bitácora\n## 2026-12-16\nhoy\n## 2026-12-15\nayer";
        _github.Files[BrainQueryService.MilestonesPath] =
            "# Hitos\n| Hito | Fecha |\n|---|---|\n| CJCA | 2027-02-28 |\n- [ ] Blog en marcha (15 ene 2027)\n- [x] Hecho 2027-01-01\n- Pasado 2026-01-01";
        await SyncAsync();

        var status = await Query().GetStatusAsync();

        Assert.Equal("# Ahora\nSemana 1", status.Now);
        Assert.Equal(["¿Qué examen antes?"], status.Questions);
        Assert.StartsWith("## 2026-12-16", status.LastLog);
        Assert.Equal(["Blog en marcha", "CJCA"], status.Milestones.Select(m => m.Text));
        Assert.Equal(29, status.Milestones[0].DaysLeft);
        Assert.Equal("sin formato", BrainQueryService.LastEntry("sin formato"));
    }

    [Fact]
    public void Table_rows_without_year_follow_the_previous_one()
    {
        var result = BrainQueryService.Milestones(
            """
            | Cuándo | Qué | Área |
            |---|---|---|
            | 16 dic 2026 | Ya pasado | A |
            | 30 dic 2026 | **Cierre** del mes | B |
            | 4-6 mar | Feria, con [[nota]] | C |
            | Marzo | Sin día | D |
            | Febrero (estimado) / 19 mar (límite) | Examen | E |
            """, new DateOnly(2026, 12, 17));

        Assert.Equal(["Cierre del mes", "Feria, con nota", "Examen"], result.Select(m => m.Text));
        Assert.Equal([new DateOnly(2026, 12, 30), new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 19)], result.Select(m => m.Date));
    }

    [Fact]
    public async Task Pending_captures_ignore_the_readme_processed_ones_and_files_not_marked_pending()
    {
        _github.Files["00-Bandeja/Capturas/README.md"] = "---\nestado: pendiente\n---\nexplicación";
        _github.Files["00-Bandeja/Capturas/2026-12-17-1000-a.md"] = "---\ntipo: idea\nestado: pendiente\n---\nuna";
        _github.Files["00-Bandeja/Capturas/2026-12-17-1100-b.md"] = "---\ntipo: idea\nestado: \"Pendiente\"\n---\notra";
        _github.Files["00-Bandeja/Capturas/2026-12-17-1200-c.md"] = "---\ntipo: idea\nestado: procesada\n---\nya";
        _github.Files["00-Bandeja/Capturas/2026-12-17-1300-d.md"] = "sin encabezado";
        _github.Files["00-Bandeja/Capturas/procesadas/2026-12-16-0900-e.md"] = "---\nestado: pendiente\n---\nvieja";
        await SyncAsync();

        Assert.Equal(2, (await Query().GetStatusAsync()).PendingCaptures);

        _github.Files.Clear();
        _github.Files["00-Bandeja/Capturas/README.md"] = "# Capturas";
        await SyncAsync();
        Assert.Equal(0, (await Query().GetStatusAsync()).PendingCaptures);
    }

    private const string DeloadNote =
        "---\ntipo: calendario\ndescargas:\n  - { inicio: 2027-03-01, fin: 2027-03-05 }\n  - { inicio: 2027-04-19, fin: 2027-04-23 }\n  - { inicio: mal, fin: 2027-05-01 }\n---\n# Semanas\n";

    [Theory]
    [InlineData(2027, 3, 1, true, 0)]   // el primer día
    [InlineData(2027, 3, 5, true, 0)]   // el último día
    [InlineData(2027, 2, 20, false, 9)] // avisa con tiempo
    public void The_deload_week_is_the_current_one_or_the_next_one_that_starts_soon(int y, int m, int d, bool active, int days)
    {
        var result = BrainQueryService.Deload(DeloadNote, new DateOnly(y, m, d));

        Assert.NotNull(result);
        Assert.Equal((active, days), (result.Active, result.DaysUntil));
        Assert.Equal(new DateOnly(2027, 3, 5), result.End);
    }

    [Fact]
    public void Nothing_is_shown_when_the_next_deload_week_is_still_far_away()
    {
        Assert.Null(BrainQueryService.Deload(DeloadNote, new DateOnly(2027, 3, 6)));
        Assert.Null(BrainQueryService.Deload(DeloadNote, new DateOnly(2027, 2, 1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sin encabezado")]
    [InlineData("---\ndescargas:\n  - { inicio: 2027-03-05, fin: 2027-03-01 }\n---\n")]
    public void A_missing_or_broken_deload_list_shows_nothing(string? note) =>
        Assert.Null(BrainQueryService.Deload(note, new DateOnly(2027, 3, 1)));

    [Fact]
    public async Task The_deload_week_is_read_from_the_synced_note()
    {
        _github.Files[BrainQueryService.DeloadPath] = DeloadNote;
        await SyncAsync();
        _time.Utc = new DateTime(2027, 2, 25, 9, 0, 0, DateTimeKind.Utc);
        var week = await Query().DeloadAsync();
        Assert.Equal((new DateOnly(2027, 3, 1), 4), (week!.Start, week.DaysUntil));
    }

    [Fact]
    public async Task A_capture_is_a_new_file_with_madrid_time_and_is_not_duplicated()
    {
        var first = await Captures().CaptureAsync(TestDb.Me, "Probar Burp con las APIs de casa ya", "aprendi",
            "https://example.com/v", "taskboard", "abc");
        var again = await Captures().CaptureAsync(TestDb.Me, "Probar Burp con las APIs de casa ya", "aprendi",
            "https://example.com/v", "taskboard", "abc");
        var second = await Captures().CaptureAsync(TestDb.Me, "Probar Burp con las APIs de casa ya", "idea", null, "taskboard");

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(
            [
                "00-Bandeja/Capturas/2026-12-17-1245-probar-burp-con-las-apis.md",
                "00-Bandeja/Capturas/2026-12-17-1245-probar-burp-con-las-apis-2.md"
            ],
            _github.Files.Keys);
        var content = _github.Files.Values.First();
        Assert.Contains("tipo: aprendi\norigen: taskboard\nfecha: 2026-12-17T12:45:00+01:00\nestado: pendiente\n", content);
        Assert.EndsWith("https://example.com/v\n", content);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task Bad_captures_are_rejected_and_a_github_failure_saves_nothing()
    {
        await Assert.ThrowsAsync<RuleException>(() => Captures().CaptureAsync(TestDb.Me, " ", "idea", null, "taskboard"));
        await Assert.ThrowsAsync<RuleException>(() => Captures().CaptureAsync(TestDb.Me, "x", "otro", null, "taskboard"));
        await Assert.ThrowsAsync<RuleException>(() => Captures().CaptureAsync(TestDb.Me, "x", "enlace", "javascript:alert(1)", "taskboard"));
        await Assert.ThrowsAsync<RuleException>(() => Captures().CaptureAsync(TestDb.Me, new string('a', 5001), "idea", null, "taskboard"));

        _github.Down = true;
        await Assert.ThrowsAsync<BrainUnavailableException>(() => Captures().CaptureAsync(TestDb.Me, "x", "idea", null, "taskboard"));
        Assert.Empty(_db.Context().BrainCaptures);
    }

    [Fact]
    public async Task Only_the_owner_sees_the_brain_and_without_configuration_nobody_does()
    {
        BrainAccess Access(BrainOptions options) => new(_db.Context(), Options.Create(options));
        var configured = new BrainOptions { GitHubToken = "t", OwnerEmail = "YO@test.local" };

        Assert.True(await Access(configured).AllowedAsync(TestDb.Me));
        Assert.False(await Access(configured).AllowedAsync(TestDb.Other));
        Assert.False(await Access(new BrainOptions { GitHubToken = "t" }).AllowedAsync(TestDb.Me));
        Assert.False(await Access(new BrainOptions { OwnerEmail = "yo@test.local" }).AllowedAsync(TestDb.Me));
    }
}

public class BrainEndpointTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<HttpResponseMessage> GetStatusAsync(string bearer)
    {
        var client = _app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", bearer);
        return await client.GetAsync("/api/brain/status");
    }

    [Fact]
    public async Task A_personal_token_needs_the_brain_scope_and_an_invalid_one_gets_nothing()
    {
        var (_, without) = await _app.UserWithTokenAsync(TaskBoard.Api.Auth.ApiScopes.GymRead);

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await GetStatusAsync(without)).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await GetStatusAsync("tb_pat_inventado")).StatusCode);
    }
}
