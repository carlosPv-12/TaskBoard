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
[Route("api/[controller]")]
[Authorize]
public class RemindersController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly MadridClock _clock;

    public RemindersController(AppDbContext context, MadridClock clock)
    {
        _clock = clock;
        _context = context;
    }

    // GET /api/Reminders?date=2026-11-01
    // "date" es el día LOCAL del móvil: define cuál es "hoy" y qué semana se cuenta.
    [HttpGet]
    public async Task<ActionResult<RemindersDto>> Get([FromQuery] DateOnly? date)
    {
        var userId = User.GetUserId();
        var today = date ?? _clock.Today;
        var weekStart = HabitProgress.StartOfWeek(today);
        var weekEnd = weekStart.AddDays(6);

        // Una sola consulta: EF traduce los Count/Any sobre Logs a subconsultas SQL
        var habits = await _context.Habits
            .Where(h => h.UserId == userId)
            .OrderBy(h => h.SortOrder)
            .ThenBy(h => h.Id)
            .Select(h => new HabitReminderDto
            {
                Id = h.Id,
                Name = h.Name,
                TimesPerWeek = h.TimesPerWeek,
                DoneThisWeek = h.Logs.Count(l => l.Completed && l.Date >= weekStart && l.Date <= weekEnd),
                DoneToday = h.Logs.Any(l => l.Completed && l.Date == today)
            })
            .ToListAsync();

        // Tareas pendientes que NO tienen el cronómetro en marcha
        var tasks = await _context.Tasks
            .Where(t => t.UserId == userId && t.ParentId == null && !t.IsDone && !t.TimeEntries.Any(e => e.StoppedAt == null))
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.CreatedAt,
                LastStop = t.TimeEntries.Max(e => (DateTime?)e.StoppedAt)
            })
            .ToListAsync();

        // Bloques pendientes de la semana, con su hora ya en UTC
        var blocks = (await _context.DayBlocks.AsNoTracking()
                .Include(b => b.DayPlan)
                .Where(b => b.DayPlan!.UserId == userId && b.DayPlan.Date >= today && b.DayPlan.Date < today.AddDays(7)
                    && b.Status == BlockStatus.Pending && b.Kind != BlockKind.Break)
                .ToListAsync())
            .Select(b => new BlockReminderDto(b.Id, b.Title, _clock.ToUtc(b.DayPlan!.Date.ToDateTime(b.Start)),
                b.PlannedMinutes, b.DayPlan.Date))
            .ToList();

        // Si el cronómetro va en un bloque, cuándo cumplirá lo previsto
        TimerReminderDto? timer = null;
        var running = await _context.TimeEntries.AsNoTracking().Include(e => e.DayBlock)
            .FirstOrDefaultAsync(e => e.UserId == userId && e.StoppedAt == null && e.DayBlockId != null);
        if (running?.DayBlock is { Status: BlockStatus.Pending or BlockStatus.InProgress } block)
        {
            var closed = (await _context.TimeEntries.AsNoTracking()
                    .Where(e => e.DayBlockId == block.Id && e.StoppedAt != null)
                    .ToListAsync())
                .Sum(e => (e.StoppedAt!.Value - e.StartedAt).TotalSeconds);
            timer = new TimerReminderDto(block.Title,
                DateTime.SpecifyKind(running.StartedAt.AddSeconds(block.PlannedMinutes * 60 - closed), DateTimeKind.Utc));
        }

        return Ok(new RemindersDto
        {
            Date = today,
            WeekStart = weekStart,
            Blocks = blocks,
            Timer = timer,
            Habits = habits,
            Tasks = tasks
                .Select(t => new TaskReminderDto
                {
                    Id = t.Id,
                    Title = t.Title,
                    // Los agregados (MAX) no pasan por el conversor de UTC: se marca a mano
                    LastActivityAt = DateTime.SpecifyKind(t.LastStop ?? t.CreatedAt, DateTimeKind.Utc)
                })
                .OrderBy(t => t.LastActivityAt)
                .ToList()
        });
    }
}
