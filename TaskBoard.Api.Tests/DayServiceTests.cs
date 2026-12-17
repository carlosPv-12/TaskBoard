using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class DayServiceTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 17);
    private readonly TestDb _db = new();

    public void Dispose() => _db.Dispose();

    private DayService Service() => new(_db.Context());

    private static SaveBlockDto Block(string start, string end, string title, int? taskId = null) =>
        new() { Start = TimeOnly.Parse(start), End = TimeOnly.Parse(end), Title = title, TaskItemId = taskId };

    [Fact]
    public async Task Planning_again_replaces_the_blocks_and_counts_minutes()
    {
        await Service().PlanAsync(TestDb.Me, Day, "Nivel normal", [Block("09:00", "11:30", "Uno")], false, ItemSource.Claude);
        var day = await Service().PlanAsync(TestDb.Me, Day, null,
            [Block("10:00", "11:00", "Dos"), Block("11:00", "11:45", "Tres")], false, ItemSource.Claude);

        Assert.Equal(["Dos", "Tres"], day.Blocks.Select(b => b.Title));
        Assert.Equal([60, 45], day.Blocks.Select(b => b.PlannedMinutes));
        Assert.Single(_db.Context().DayPlans);
    }

    [Fact]
    public async Task A_started_day_is_only_replaced_when_asked()
    {
        var day = await Service().PlanAsync(TestDb.Me, Day, null, [Block("09:00", "10:00", "Uno")], false, ItemSource.Claude);
        await Service().SetStatusAsync(TestDb.Me, day.Blocks[0].Id, BlockStatus.Done);

        await Assert.ThrowsAsync<RuleException>(() =>
            Service().PlanAsync(TestDb.Me, Day, null, [Block("12:00", "13:00", "Otro")], false, ItemSource.Claude));
        var replaced = await Service().PlanAsync(TestDb.Me, Day, null, [Block("12:00", "13:00", "Otro")], true, ItemSource.Claude);
        Assert.Equal("Otro", Assert.Single(replaced.Blocks).Title);
    }

    [Fact]
    public async Task Overlaps_bad_hours_and_other_users_are_rejected()
    {
        await Assert.ThrowsAsync<RuleException>(() => Service().PlanAsync(TestDb.Me, Day, null,
            [Block("09:00", "10:00", "A"), Block("09:30", "11:00", "B")], false, ItemSource.App));
        await Assert.ThrowsAsync<RuleException>(() => Service().AddBlockAsync(TestDb.Me, Day, Block("10:00", "09:00", "Al revés")));

        var mine = await Service().AddBlockAsync(TestDb.Me, Day, Block("09:00", "10:00", "Mío"));
        Assert.Null(await Service().SetStatusAsync(TestDb.Other, mine.Id, BlockStatus.Done));
        Assert.False((await Service().GetAsync(TestDb.Other, Day)).Exists);
    }

    [Fact]
    public async Task Deleting_the_linked_task_keeps_the_block()
    {
        var tasks = new TaskService(_db.Context(), TestDb.Clock);
        var task = await tasks.CreateAsync(TestDb.Me, new() { Title = "PortSwigger" });
        await Service().AddBlockAsync(TestDb.Me, Day, Block("09:00", "10:00", "Labs", task.Id));

        Assert.True(await new TaskService(_db.Context(), TestDb.Clock).DeleteAsync(TestDb.Me, task.Id));

        var block = Assert.Single((await Service().GetAsync(TestDb.Me, Day)).Blocks);
        Assert.Null(block.TaskItemId);
    }
}
