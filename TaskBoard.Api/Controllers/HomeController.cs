using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Services;
using TaskBoard.Api.Services.Brain;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/home")]
[Authorize]
public class HomeController(DashboardService dashboard, HomeWidgetService widgets, BrainAccess brain, BrainQueryService notes) : ControllerBase
{
    [HttpGet("layout")]
    public async Task<ActionResult<DashboardLayoutDto>> GetLayout() =>
        await dashboard.GetAsync(User.GetUserId());

    [HttpPut("layout")]
    public async Task<ActionResult<DashboardLayoutDto>> SaveLayout(DashboardLayoutDto layout)
    {
        try
        {
            return await dashboard.SaveAsync(User.GetUserId(), layout);
        }
        catch (RuleException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("widgets/{type}")]
    public async Task<IActionResult> Widget(string type, [FromQuery] int? areaId)
    {
        var userId = User.GetUserId();
        object? data = type switch
        {
            "today" => await widgets.TodayAsync(userId),
            "timer" => await widgets.TimerAsync(userId),
            "gym" => await widgets.GymAsync(userId),
            "habits" => await widgets.HabitsAsync(userId),
            "tasks" => await widgets.TasksAsync(userId, areaId),
            "plan" => await widgets.PlanAsync(userId),
            "body" => await widgets.BodyAsync(userId),
            "brain" => await BrainAsync(userId),
            _ => null
        };
        return data is null ? NotFound() : Ok(data);
    }

    private async Task<BrainWidgetDto> BrainAsync(int userId)
    {
        if (!await brain.AllowedAsync(userId)) return new(false, [], 0);
        var status = await notes.GetStatusAsync();
        return new(true, status.Questions.Take(5).ToList(), status.PendingCaptures);
    }
}
