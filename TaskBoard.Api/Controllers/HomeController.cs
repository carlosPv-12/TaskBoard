using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/home")]
[Authorize]
public class HomeController(DashboardService dashboard, HomeWidgetService widgets) : ControllerBase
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
            _ => null
        };
        return data is null ? NotFound() : Ok(data);
    }
}
