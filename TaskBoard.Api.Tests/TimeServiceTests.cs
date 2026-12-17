using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class TimeServiceTests : IDisposable
{
    // Las 12:00 de Madrid (11:00 UTC en invierno)
    private readonly FakeTime _time = new(new DateTime(2026, 12, 17, 11, 0, 0));
    private readonly TestDb _db = new();
    private static readonly DateOnly Day = new(2026, 12, 17);

    public void Dispose() => _db.Dispose();

    private MadridClock Clock => new(_time);
    private TimeService Service() => new(_db.Context(), Clock);
    private static DateTime At(int hour, int minute = 0) => new(2026, 12, 17, hour, minute, 0);

    private async Task<int> TaskAsync(string title) =>
        (await new TaskService(_db.Context(), Clock).CreateAsync(TestDb.Me, new() { Title = title })).Id;

    private Task<TimeEntry> Register(int taskId, DateTime start, DateTime end) =>
        Service().RegisterAsync(TestDb.Me, new(taskId, null, null, start, end, null), EntrySource.Claude);

    [Fact]
    public async Task Manual_time_is_stored_in_utc_and_rejects_overlaps_and_limits()
    {
        var task = await TaskAsync("PortSwigger");
        var entry = await Register(task, At(9, 10), At(11, 40));
        Assert.Equal(new DateTime(2026, 12, 17, 8, 10, 0), entry.StartedAt);

        var clash = await Assert.ThrowsAsync<RuleException>(() => Register(task, At(11), At(11, 50)));
        Assert.Contains("PortSwigger", clash.Message);
        Assert.Contains("09:10-11:40", clash.Message);

        var tooLong = await Assert.ThrowsAsync<RuleException>(() => Register(task, At(1), At(9, 5)));
        Assert.Contains("8 horas", tooLong.Message);
        await Assert.ThrowsAsync<RuleException>(() => Register(task, At(11, 45), At(12, 30))); // en el futuro
        await Assert.ThrowsAsync<RuleException>(() => Register(task, At(11, 50), At(11, 45))); // al revés
        await Register(task, At(11, 40), At(12)); // pegado, sin solapar
    }

    [Fact]
    public async Task Starting_a_second_timer_stops_the_first()
    {
        var first = await TaskAsync("Primera");
        var second = await TaskAsync("Segunda");
        await Service().StartAsync(TestDb.Me, first, null, null, EntrySource.App);
        var result = await Service().StartAsync(TestDb.Me, second, null, null, EntrySource.Claude);

        Assert.Equal(["Primera"], result.Stopped);
        Assert.Single(_db.Context().TimeEntries.Where(e => e.StoppedAt == null));
        Assert.Equal("Segunda", (await Service().ActiveAsync(TestDb.Me))!.Title);
        Assert.Equal(TaskState.InProgress, _db.Context().Tasks.Single(t => t.Id == second).Status);
    }

    [Fact]
    public async Task Time_links_to_the_block_and_survives_replacing_the_day()
    {
        var task = await TaskAsync("Labs");
        var block = await new DayService(_db.Context()).AddBlockAsync(TestDb.Me, Day,
            new() { Start = new(11, 0), End = new(13, 0), Title = "Ciberseguridad", TaskItemId = task });

        var (entry, title, _) = await Service().StartAsync(TestDb.Me, task, null, null, EntrySource.App);
        Assert.Equal((block.Id, "Ciberseguridad"), (entry.DayBlockId, title));
        _time.Utc = _time.Utc.AddMinutes(30);
        await Service().StopAsync(TestDb.Me);

        SaveBlockDto replacement = new() { Start = new(11, 0), End = new(12, 0), Title = "Nuevo", TaskItemId = task };
        await Assert.ThrowsAsync<RuleException>(() =>
            new DayService(_db.Context()).PlanAsync(TestDb.Me, Day, null, [replacement], false, ItemSource.Claude));
        var replaced = await new DayService(_db.Context())
            .PlanAsync(TestDb.Me, Day, null, [replacement], true, ItemSource.Claude);

        Assert.Equal(1800, Assert.Single(replaced.Blocks).TrackedSeconds);
    }

    private async Task<DayBlock> BlockAsync(int? taskId, int? areaId, string title = "Bloque")
    {
        var dto = await new DayService(_db.Context()).AddBlockAsync(TestDb.Me, Day,
            new() { Start = new(9, 0), End = new(10, 0), Title = title, TaskItemId = taskId, AreaId = areaId });
        return _db.Context().DayBlocks.Single(b => b.Id == dto.Id);
    }

    private async Task<int> AreaAsync() => (await AreaService.ListAsync(_db.Context(), TestDb.Me))[0].Id;

    [Fact]
    public async Task Replacing_the_day_without_an_equivalent_block_keeps_the_time_unlinked()
    {
        var task = await TaskAsync("Antigua");
        await BlockAsync(task, null);
        await Register(task, At(9), At(10));
        Assert.NotNull(_db.Context().TimeEntries.Single().DayBlockId);

        await new DayService(_db.Context()).PlanAsync(TestDb.Me, Day, null,
            [new() { Start = new(15, 0), End = new(16, 0), Title = "Otra cosa" }], true, ItemSource.Claude);

        var entry = _db.Context().TimeEntries.Single();
        Assert.Equal(((int?)null, (int?)task), (entry.DayBlockId, entry.TaskItemId));
    }

    [Fact]
    public async Task Deleting_a_block_keeps_its_time()
    {
        var area = await AreaAsync();
        var block = await BlockAsync(null, area);
        await Service().RegisterAsync(TestDb.Me, new(null, block.Id, null, At(9), At(10), null), EntrySource.App);

        Assert.True(await new DayService(_db.Context()).DeleteBlockAsync(TestDb.Me, block.Id));

        var entry = _db.Context().TimeEntries.Single();
        Assert.Equal(((int?)null, (int?)area), (entry.DayBlockId, entry.AreaId));
    }

    [Fact]
    public async Task Deleting_an_area_keeps_its_time()
    {
        var area = await AreaAsync();
        await BlockAsync(null, area);
        await Service().RegisterAsync(TestDb.Me, new(null, null, area, At(9), At(10), null), EntrySource.App);

        using (var context = _db.Context())
        {
            context.Areas.Remove(context.Areas.Single(a => a.Id == area));
            await context.SaveChangesAsync();
        }

        var entry = _db.Context().TimeEntries.Single();
        Assert.Null(entry.AreaId);
        Assert.NotNull(entry.StoppedAt);
    }

    [Fact]
    public async Task Deleting_a_task_keeps_its_time_with_the_area()
    {
        var area = await AreaAsync();
        var tasks = new TaskService(_db.Context(), Clock);
        var parent = await tasks.CreateAsync(TestDb.Me, new() { Title = "Curso", Kind = TaskKind.Course, AreaId = area });
        var child = await tasks.CreateAsync(TestDb.Me, new() { Title = "Módulo", ParentId = parent.Id });
        var loose = await TaskAsync("Sin área");
        await Register(parent.Id, At(7), At(8));
        await Register(loose, At(8), At(9));
        // Tramo antiguo sin área copiada y cronómetro en marcha en la subtarea
        using (var context = _db.Context())
        {
            context.TimeEntries.Single(e => e.TaskItemId == parent.Id).AreaId = null;
            await context.SaveChangesAsync();
        }
        await Service().StartAsync(TestDb.Me, child.Id, null, null, EntrySource.App);
        _time.Utc = _time.Utc.AddMinutes(10);

        Assert.True(await new TaskService(_db.Context(), Clock).DeleteAsync(TestDb.Me, parent.Id));
        Assert.True(await new TaskService(_db.Context(), Clock).DeleteAsync(TestDb.Me, loose));

        var entries = _db.Context().TimeEntries.OrderBy(e => e.StartedAt).ToList();
        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.Null(e.TaskItemId));
        Assert.All(entries, e => Assert.NotNull(e.StoppedAt));
        Assert.Equal([area, null, area], entries.Select(e => e.AreaId));
    }

    [Fact]
    public async Task Other_users_cannot_touch_the_time()
    {
        var task = await TaskAsync("Mía");
        await Register(task, At(9), At(10));
        await Assert.ThrowsAsync<RuleException>(() =>
            Service().RegisterAsync(TestDb.Other, new(task, null, null, At(9), At(10), null), EntrySource.App));
        var id = _db.Context().TimeEntries.Single().Id;
        Assert.False(await Service().DeleteAsync(TestDb.Other, id));
    }
}
