using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/time")]
[Authorize]
public class TimeController(TimeService time) : ControllerBase
{
    /// <summary>El cronómetro en marcha; 204 si no hay ninguno.</summary>
    [HttpGet("active")]
    public async Task<IActionResult> Active() =>
        await time.ActiveAsync(User.GetUserId()) is { } active ? Ok(active) : NoContent();

    [HttpPost("start")]
    public async Task<IActionResult> Start(StartTimerDto dto)
    {
        var result = await time.StartAsync(User.GetUserId(), dto.TaskId, dto.BlockId, dto.AreaId, EntrySource.App);
        return Ok(new { entryId = result.Entry.Id, stopped = result.Stopped });
    }

    [HttpPost("stop")]
    public async Task<IActionResult> Stop()
    {
        await time.StopAsync(User.GetUserId());
        return NoContent();
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterTimeDto dto)
    {
        var entry = await time.RegisterAsync(User.GetUserId(), dto, EntrySource.Manual);
        return Ok(new { entryId = entry.Id });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RegisterTimeDto dto) =>
        await time.UpdateAsync(User.GetUserId(), id, dto.Start, dto.End, dto.Note) ? NoContent() : NotFound();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) =>
        await time.DeleteAsync(User.GetUserId(), id) ? NoContent() : NotFound();
}
