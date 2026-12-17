using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/day")]
[Authorize]
public class DayController(DayService days) : ControllerBase
{
    [HttpGet("{date}")]
    public async Task<ActionResult<DayDto>> Get(DateOnly date) => Ok(await days.GetAsync(User.GetUserId(), date));

    [HttpPut("{date}/note")]
    public async Task<IActionResult> SetNote(DateOnly date, DayNoteDto dto)
    {
        await days.SetNoteAsync(User.GetUserId(), date, dto.Note);
        return NoContent();
    }

    [HttpPost("{date}/blocks")]
    public async Task<ActionResult<BlockDto>> AddBlock(DateOnly date, SaveBlockDto dto) =>
        Ok(await days.AddBlockAsync(User.GetUserId(), date, dto));

    [HttpPut("blocks/{id:int}")]
    public async Task<ActionResult<BlockDto>> UpdateBlock(int id, SaveBlockDto dto) =>
        await days.UpdateBlockAsync(User.GetUserId(), id, dto) is { } block ? Ok(block) : NotFound();

    [HttpPut("blocks/{id:int}/status")]
    public async Task<ActionResult<BlockDto>> SetStatus(int id, BlockStatusDto dto) =>
        await days.SetStatusAsync(User.GetUserId(), id, dto.Status) is { } block ? Ok(block) : NotFound();

    [HttpDelete("blocks/{id:int}")]
    public async Task<IActionResult> DeleteBlock(int id) =>
        await days.DeleteBlockAsync(User.GetUserId(), id) ? NoContent() : NotFound();
}
