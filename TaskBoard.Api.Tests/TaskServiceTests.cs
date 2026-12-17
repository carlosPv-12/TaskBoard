using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class TaskServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly FakeTime _time = new(new DateTime(2026, 12, 17, 10, 0, 0));

    public void Dispose() => _db.Dispose();

    private TaskService Service() => new(_db.Context(), new MadridClock(_time));

    private async Task<TaskDto> ReadAsync(int id) => (await Service().GetAsync(TestDb.Me, id))!;

    private async Task TrackAsync(int taskId, int minutes)
    {
        using var context = _db.Context();
        context.TimeEntries.Add(new TimeEntry { UserId = TestDb.Me, TaskItemId = taskId, StartedAt = _time.Utc, StoppedAt = _time.Utc.AddMinutes(minutes) });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Manual_percent_is_the_stored_value_and_done_is_always_100()
    {
        var task = await Service().CreateAsync(TestDb.Me, new() { Title = "CJCA", Kind = TaskKind.Goal, ProgressPercent = 30 });
        Assert.Equal(30, (await ReadAsync(task.Id)).Percent);

        await Service().UpdateAsync(TestDb.Me, task.Id, new() { Title = "CJCA", Status = TaskState.Done });
        var done = await ReadAsync(task.Id);
        Assert.Equal((100, true), (done.Percent, done.IsDone));
    }

    [Fact]
    public async Task Subtasks_percent_counts_the_done_ones()
    {
        var project = await Service().CreateAsync(TestDb.Me, new() { Title = "Portfolio", Kind = TaskKind.Project });
        Assert.Equal(0, (await ReadAsync(project.Id)).Percent);

        foreach (var (title, status) in new[] { ("Diseño", TaskState.Done), ("Texto", TaskState.Pending), ("Publicar", TaskState.Pending) })
            await Service().CreateAsync(TestDb.Me, new() { Title = title, ParentId = project.Id, Status = status });

        var read = await ReadAsync(project.Id);
        Assert.Equal((33, 3), (read.Percent, read.Subtasks.Count));
        Assert.Single(await Service().ListAsync(TestDb.Me));
    }

    [Fact]
    public async Task Time_percent_includes_subtasks_and_stops_at_100()
    {
        var course = await Service().CreateAsync(TestDb.Me, new() { Title = "CS50P", Kind = TaskKind.Course, TargetMinutes = 120 });
        var week = await Service().CreateAsync(TestDb.Me, new() { Title = "Semana 1", ParentId = course.Id });
        await TrackAsync(course.Id, 30);
        await TrackAsync(week.Id, 30);
        Assert.Equal((50, 3600), ((await ReadAsync(course.Id)).Percent, (await ReadAsync(course.Id)).TrackedSeconds));

        await TrackAsync(course.Id, 500);
        Assert.Equal(100, (await ReadAsync(course.Id)).Percent);
    }

    [Fact]
    public async Task Rules_are_enforced_and_deleting_removes_subtasks()
    {
        await Assert.ThrowsAsync<RuleException>(() => Service().CreateAsync(TestDb.Me, new() { Title = "Enlace", Url = "javascript:alert(1)" }));
        var parent = await Service().CreateAsync(TestDb.Me, new() { Title = "Principal", Kind = TaskKind.Project });
        var child = await Service().CreateAsync(TestDb.Me, new() { Title = "Paso uno", ParentId = parent.Id });
        await Assert.ThrowsAsync<RuleException>(() => Service().CreateAsync(TestDb.Me, new() { Title = "Nieta", ParentId = child.Id }));
        await Assert.ThrowsAsync<RuleException>(() => Service().CreateAsync(TestDb.Other, new() { Title = "Ajena", ParentId = parent.Id }));

        Assert.False(await Service().DeleteAsync(TestDb.Other, parent.Id));
        Assert.True(await Service().DeleteAsync(TestDb.Me, parent.Id));
        Assert.Empty(_db.Context().Tasks);
    }
}
