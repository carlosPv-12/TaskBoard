using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/tasks/{taskId}/timeentries")]
[Authorize]
public class TimeEntriesController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly TimeService _time;

    public TimeEntriesController(AppDbContext context, TimeService time)
    {
        _context = context;
        _time = time;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TimeEntryDto>>> GetAll(int taskId)
    {
        var userId = User.GetUserId();

        var taskExists = await _context.Tasks
            .AnyAsync(t => t.Id == taskId && t.UserId == userId);

        if (!taskExists)
        {
            return NotFound();
        }

        var entries = await _context.TimeEntries
            .Where(e => e.TaskItemId == taskId)
            .OrderByDescending(e => e.StartedAt)
            .ToListAsync();

        return Ok(entries.Select(MapToDto));
    }

    [HttpPost("start")]
    public async Task<ActionResult<TimeEntryDto>> Start(int taskId)
    {
        var userId = User.GetUserId();

        var taskExists = await _context.Tasks.AnyAsync(t => t.Id == taskId && t.UserId == userId);
        if (!taskExists)
        {
            return NotFound();
        }

        if (await _context.TimeEntries.AnyAsync(e => e.TaskItemId == taskId && e.StoppedAt == null))
        {
            return BadRequest(new { error = "Ya hay un cronómetro activo para esta tarea." });
        }

        var (entry, _, _) = await _time.StartAsync(userId, taskId, null, null, EntrySource.App);
        return Ok(MapToDto(entry));
    }

    [HttpPost("{entryId}/stop")]
    public async Task<ActionResult<TimeEntryDto>> Stop(int taskId, int entryId)
    {
        var userId = User.GetUserId();

        var taskExists = await _context.Tasks
            .AnyAsync(t => t.Id == taskId && t.UserId == userId);

        if (!taskExists)
        {
            return NotFound();
        }

        var entry = await _context.TimeEntries
            .FirstOrDefaultAsync(e => e.Id == entryId && e.TaskItemId == taskId);

        if (entry is null)
        {
            return NotFound();
        }

        if (entry.StoppedAt is not null)
        {
            return BadRequest(new { error = "Este cronómetro ya está parado." });
        }

        await _time.StopAsync(userId, entryId);

        return Ok(MapToDto(entry));
    }

    private static TimeEntryDto MapToDto(TimeEntry entry)
    {
        int? durationSeconds = entry.StoppedAt is null
            ? null
            : (int)(entry.StoppedAt.Value - entry.StartedAt).TotalSeconds;

        return new TimeEntryDto
        {
            Id = entry.Id,
            StartedAt = entry.StartedAt,
            StoppedAt = entry.StoppedAt,
            DurationSeconds = durationSeconds,
            Note = entry.Note,
            Source = entry.Source
        };
    }
}