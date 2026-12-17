using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/gym/stats")]
[Authorize]
public class GymStatsController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly MadridClock _clock;

    public GymStatsController(AppDbContext context, MadridClock clock)
    {
        _clock = clock;
        _context = context;
    }

    private DateOnly Today => _clock.Today;

    [HttpGet("overview")]
    public async Task<ActionResult<OverviewStatsDto>> Overview([FromQuery] int weeks = 12) =>
        Ok(await GymStatsService.OverviewAsync(_context, User.GetUserId(), weeks, Today));

    [HttpGet("exercise/{id}")]
    public async Task<ActionResult<ExerciseStatsDto>> Exercise(int id)
    {
        var stats = await GymStatsService.ExerciseAsync(_context, User.GetUserId(), id);

        return stats is null ? NotFound() : Ok(stats);
    }

    [HttpGet("muscles")]
    public async Task<ActionResult<MuscleStatsDto>> Muscles([FromQuery] int weeks = 8) =>
        Ok(await GymStatsService.MusclesAsync(_context, User.GetUserId(), weeks, Today));

    [HttpGet("body")]
    public async Task<ActionResult<BodyStatsDto>> Body() =>
        Ok(await GymStatsService.BodyAsync(_context, User.GetUserId(), Today));
}
