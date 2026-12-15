using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Controllers;

/// <summary>Ajustes del gimnasio de cada usuario.</summary>
[ApiController]
[Route("api/gym/settings")]
[Authorize]
public class GymSettingsController : ControllerBase
{
    private readonly AppDbContext _context;

    public GymSettingsController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<GymSettingsDto>> Get()
    {
        var userId = User.GetUserId();
        var profile = await _context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);

        return Ok(new GymSettingsDto { GymHabitId = profile?.GymHabitId });
    }

    [HttpPut]
    public async Task<ActionResult<GymSettingsDto>> Save(GymSettingsDto dto)
    {
        var userId = User.GetUserId();

        // Un hábito concreto tiene que ser del usuario (0 = ninguno, null = el llamado "Gimnasio")
        if (dto.GymHabitId is > 0 &&
            !await _context.Habits.AnyAsync(h => h.Id == dto.GymHabitId && h.UserId == userId))
        {
            return BadRequest(new { error = "El hábito indicado no existe." });
        }

        var profile = await _context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile is null)
        {
            profile = new UserProfile { UserId = userId };
            _context.UserProfiles.Add(profile);
        }

        profile.GymHabitId = dto.GymHabitId;
        await _context.SaveChangesAsync();

        return Ok(new GymSettingsDto { GymHabitId = profile.GymHabitId });
    }
}
