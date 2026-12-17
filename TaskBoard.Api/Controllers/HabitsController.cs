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
public class HabitsController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly MadridClock _clock;

    public HabitsController(AppDbContext context, MadridClock clock)
    {
        _clock = clock;
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<HabitDto>>> GetAll()
    {
        var userId = User.GetUserId();

        var habits = await _context.Habits
            .Where(h => h.UserId == userId)
            .OrderBy(h => h.SortOrder)
            .ThenBy(h => h.Id)
            .ToListAsync();

        return Ok(habits.Select(MapToDto));
    }

    // GET /api/Habits/logs?from=2026-09-20&to=2026-09-26
    // Devuelve los logs de TODOS los hábitos del usuario en un rango, en una sola petición.
    [HttpGet("logs")]
    public async Task<ActionResult<IEnumerable<HabitLogDto>>> GetLogs(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to)
    {
        var userId = User.GetUserId();
        var today = _clock.Today;

        var rangeTo = to ?? today;
        var rangeFrom = from ?? rangeTo.AddDays(-6);

        var logs = await _context.HabitLogs
            .Where(l => l.Habit!.UserId == userId && l.Date >= rangeFrom && l.Date <= rangeTo)
            .Select(l => new HabitLogDto
            {
                HabitId = l.HabitId,
                Date = l.Date,
                Completed = l.Completed
            })
            .ToListAsync();

        return Ok(logs);
    }

    [HttpPost]
    public async Task<ActionResult<HabitDto>> Create(CreateHabitDto dto)
    {
        var userId = User.GetUserId();

        var maxOrder = await _context.Habits
            .Where(h => h.UserId == userId)
            .Select(h => (int?)h.SortOrder)
            .MaxAsync() ?? -1;

        var habit = new Habit
        {
            UserId = userId,
            Name = dto.Name,
            TimesPerWeek = dto.TimesPerWeek,
            SortOrder = maxOrder + 1,
            CreatedAt = DateTime.UtcNow
        };

        _context.Habits.Add(habit);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetAll), MapToDto(habit));
    }

    // PUT /api/Habits/5
    // Renombrar o cambiar el objetivo semanal. El historial (logs) se conserva tal cual.
    [HttpPut("{id:int}")]
    public async Task<ActionResult<HabitDto>> Update(int id, UpdateHabitDto dto)
    {
        var userId = User.GetUserId();

        var habit = await _context.Habits
            .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

        if (habit is null)
        {
            return NotFound();
        }

        habit.Name = dto.Name.Trim();
        habit.TimesPerWeek = dto.TimesPerWeek;
        await _context.SaveChangesAsync();

        return Ok(MapToDto(habit));
    }

    // PUT /api/Habits/reorder
    // Recibe TODOS los IDs del usuario en el nuevo orden y los renumera en una transacción.
    [HttpPut("reorder")]
    public async Task<IActionResult> Reorder(ReorderHabitsDto dto)
    {
        var userId = User.GetUserId();

        var habits = await _context.Habits
            .Where(h => h.UserId == userId)
            .ToListAsync();

        // Validación: la lista debe contener exactamente los hábitos del usuario, sin repetidos ni ajenos
        var sameSet = dto.HabitIds.Count == habits.Count
            && dto.HabitIds.Distinct().Count() == habits.Count
            && habits.All(h => dto.HabitIds.Contains(h.Id));

        if (!sameSet)
        {
            return BadRequest("La lista debe contener exactamente todos tus hábitos, sin repetidos.");
        }

        for (var i = 0; i < dto.HabitIds.Count; i++)
        {
            habits.First(h => h.Id == dto.HabitIds[i]).SortOrder = i;
        }

        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = User.GetUserId();

        var habit = await _context.Habits
            .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

        if (habit is null)
        {
            return NotFound();
        }

        _context.Habits.Remove(habit);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpPost("{id:int}/logs")]
    public async Task<IActionResult> ToggleLog(int id, ToggleHabitLogDto dto)
    {
        var userId = User.GetUserId();

        var habit = await _context.Habits
            .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

        if (habit is null)
        {
            return NotFound();
        }

        var log = await _context.HabitLogs
            .FirstOrDefaultAsync(l => l.HabitId == id && l.Date == dto.Date);

        if (log is null)
        {
            log = new HabitLog
            {
                HabitId = id,
                Date = dto.Date,
                Completed = dto.Completed
            };
            _context.HabitLogs.Add(log);
        }
        else
        {
            log.Completed = dto.Completed;
        }

        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet("{id:int}/stats")]
    public async Task<ActionResult<HabitStatsDto>> GetStats(int id)
    {
        var userId = User.GetUserId();

        var habit = await _context.Habits
            .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

        if (habit is null)
        {
            return NotFound();
        }

        var createdDate = DateOnly.FromDateTime(_clock.ToLocal(habit.CreatedAt));

        // Defensa: se ignoran logs anteriores a la creación del hábito (datos de prueba, etc.)
        var logs = await _context.HabitLogs
            .Where(l => l.HabitId == id && l.Date >= createdDate)
            .ToListAsync();

        // El "hoy" del usuario: el contenedor va en UTC
        var today = _clock.Today;

        var completedDates = logs
            .Where(l => l.Completed)
            .Select(l => l.Date)
            .ToHashSet();

        var stats = HabitProgress.Calculate(habit.TimesPerWeek, createdDate, today, completedDates);

        return Ok(new HabitStatsDto
        {
            HabitName = habit.Name,
            TimesPerWeek = habit.TimesPerWeek,
            TotalLogs = logs.Count,
            CompletedLogs = completedDates.Count,
            CompletionRate = Math.Round(stats.CompletionRate, 1),
            CurrentStreak = stats.CurrentStreak,
            StreakUnit = stats.StreakUnit
        });
    }

    private static HabitDto MapToDto(Habit habit)
    {
        return new HabitDto
        {
            Id = habit.Id,
            Name = habit.Name,
            TimesPerWeek = habit.TimesPerWeek,
            CreatedAt = habit.CreatedAt
        };
    }
}