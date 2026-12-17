using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class HomeTests : IDisposable
{
    private readonly FakeTime _time = new(new DateTime(2026, 12, 18, 11, 0, 0));
    private readonly TestDb _db = new();

    public void Dispose() => _db.Dispose();

    private MadridClock Clock => new(_time);
    private DashboardService Dashboard() => new(_db.Context(), Clock);

    private HomeWidgetService Widgets()
    {
        var context = _db.Context();
        return new(context, Clock, new DayService(context), new TimeService(context, Clock), new TaskService(context, Clock));
    }

    [Fact]
    public async Task Unknown_types_and_duplicates_are_ignored_and_sizes_are_fixed()
    {
        var saved = await Dashboard().SaveAsync(TestDb.Me, new(1,
        [
            new("a", "today", "S"),
            new("b", "futuro", "M"),
            new("a", "gym", "M"),
            new("c", "tasks", "L", new(5)),
            new("d", "body", "M", new(5))
        ]));

        Assert.Equal(["a", "c", "d"], saved.Widgets.Select(w => w.Id));
        Assert.Equal("L", saved.Widgets[0].Size); // «Hoy» no admite S
        Assert.Equal(5, saved.Widgets[1].Settings!.AreaId);
        Assert.Null(saved.Widgets[2].Settings); // solo «Tareas largas» tiene ajustes
        Assert.Equal(["a", "c", "d"], (await Dashboard().GetAsync(TestDb.Me)).Widgets.Select(w => w.Id));
    }

    [Fact]
    public async Task Invalid_layouts_are_rejected_and_each_user_has_its_own()
    {
        await Assert.ThrowsAsync<RuleException>(() => Dashboard().SaveAsync(TestDb.Me, new(2, [])));
        await Assert.ThrowsAsync<RuleException>(() => Dashboard().SaveAsync(TestDb.Me, new(1, null!)));
        var many = Enumerable.Range(0, 21).Select(i => new DashboardWidgetDto($"w{i}", "body", "S")).ToList();
        await Assert.ThrowsAsync<RuleException>(() => Dashboard().SaveAsync(TestDb.Me, new(1, many)));

        await Dashboard().SaveAsync(TestDb.Me, new(1, []));
        Assert.Empty((await Dashboard().GetAsync(TestDb.Me)).Widgets); // vaciar Inicio se respeta
        Assert.Equal(7, (await Dashboard().GetAsync(TestDb.Other)).Widgets.Count);
    }

    [Fact]
    public async Task Broken_saved_json_falls_back_to_the_default()
    {
        using (var context = _db.Context())
        {
            context.UserDashboards.Add(new UserDashboard { UserId = TestDb.Me, LayoutJson = "{no" });
            await context.SaveChangesAsync();
        }

        Assert.Equal(7, (await Dashboard().GetAsync(TestDb.Me)).Widgets.Count);
    }

    [Fact]
    public async Task Plan_counts_study_hours_since_the_start_and_goal_tasks()
    {
        var context = _db.Context();
        var areas = await AreaService.ListAsync(context, TestDb.Me);
        var study = areas[0].Id;
        var personal = areas.Single(a => a.Name == AreaService.PersonalName).Id;
        var time = new TimeService(context, Clock);
        DateTime At(int day, int hour) => new(2026, 12, day, hour, 0, 0);
        await time.RegisterAsync(TestDb.Me, new(null, null, study, At(16, 9), At(16, 11), null), EntrySource.App); // antes del plan
        await time.RegisterAsync(TestDb.Me, new(null, null, study, At(17, 9), At(17, 12), null), EntrySource.App);
        await time.RegisterAsync(TestDb.Me, new(null, null, personal, At(17, 13), At(17, 14), null), EntrySource.App);

        var tasks = new TaskService(_db.Context(), Clock);
        var goal = await tasks.CreateAsync(TestDb.Me, new() { Title = "CJCA", Kind = TaskKind.Goal, DueDate = new(2027, 2, 28) });
        await tasks.CreateAsync(TestDb.Me, new() { Title = "Otro examen", Kind = TaskKind.Goal });
        using (var c = _db.Context())
        {
            c.Tasks.Single(t => t.Title == "Otro examen").SetStatus(TaskState.Done);
            await c.SaveChangesAsync();
        }

        var plan = await Widgets().PlanAsync(TestDb.Me);

        Assert.Equal(3, plan.Hours);
        Assert.Equal((1, 2), (plan.MilestonesDone, plan.MilestonesTotal));
        Assert.Equal(20, plan.Percent); // 3/1320 × 0,6 + 1/2 × 0,4
        Assert.Equal(goal.Id, Assert.Single(plan.Exams).TaskId);
        Assert.Equal(72, plan.Exams[0].DaysLeft);
    }

    [Fact]
    public void Improved_exercises_compare_the_last_30_days_with_what_came_before()
    {
        var today = new DateOnly(2026, 12, 18);
        SetRecord Set(int exercise, DateOnly date, decimal load) =>
            new(1, date, 1, exercise, $"E{exercise}", "Pecho", "", LoadMode.External, false, 1, load, load);

        var result = HomeWidgetService.Improved(
        [
            Set(1, today.AddDays(-60), 100), Set(1, today, 110),
            Set(2, today.AddDays(-60), 100), Set(2, today, 90),
            Set(3, today, 80)
        ], today);

        Assert.Equal(1, Assert.Single(result).ExerciseId);
    }
}
