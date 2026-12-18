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

        return Ok(Map(profile));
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
        // Los valores por defecto no se guardan: si algún día cambian, los sigue quien no los tocó
        profile.RestBasicSeconds = dto.RestBasicSeconds == GymSettingsDto.DefaultBasicRest ? null : dto.RestBasicSeconds;
        profile.RestOtherSeconds = dto.RestOtherSeconds == GymSettingsDto.DefaultOtherRest ? null : dto.RestOtherSeconds;
        await _context.SaveChangesAsync();

        return Ok(Map(profile));
    }

    private static GymSettingsDto Map(UserProfile? profile) => new()
    {
        GymHabitId = profile?.GymHabitId,
        RestBasicSeconds = profile?.RestBasicSeconds ?? GymSettingsDto.DefaultBasicRest,
        RestOtherSeconds = profile?.RestOtherSeconds ?? GymSettingsDto.DefaultOtherRest
    };
}
