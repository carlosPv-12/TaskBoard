using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

/// <summary>Perfil corporal e historial de medidas.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BodyController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly MadridClock _clock;

    public BodyController(AppDbContext context, MadridClock clock)
    {
        _clock = clock;
        _context = context;
    }

    [HttpGet("profile")]
    public async Task<ActionResult<UserProfileDto>> GetProfile()
    {
        var userId = User.GetUserId();
        var profile = await _context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);

        // Sin perfil todavía: se devuelve vacío en vez de 404, la pantalla es la misma
        return Ok(MapProfile(profile));
    }

    [HttpPut("profile")]
    public async Task<ActionResult<UserProfileDto>> SaveProfile(UserProfileDto dto)
    {
        if (dto.BirthDate is { } birth &&
            (birth < new DateOnly(1900, 1, 1) || birth > Today().AddYears(-10)))
        {
            return BadRequest(new { error = "Revisa la fecha de nacimiento." });
        }

        var userId = User.GetUserId();
        var profile = await _context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile is null)
        {
            profile = new UserProfile { UserId = userId };
            _context.UserProfiles.Add(profile);
        }

        profile.Sex = dto.Sex;
        profile.BirthDate = dto.BirthDate;
        profile.HeightCm = dto.HeightCm;
        profile.ActivityLevel = dto.ActivityLevel;
        profile.Goal = dto.Goal;
        await _context.SaveChangesAsync();

        return Ok(MapProfile(profile));
    }

    /// <summary>Historial, lo más reciente primero.</summary>
    [HttpGet("measurements")]
    public async Task<ActionResult<IEnumerable<BodyMeasurementDto>>> GetMeasurements()
    {
        var userId = User.GetUserId();

        var measurements = await _context.BodyMeasurements
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.Date)
            .ToListAsync();

        return Ok(measurements.Select(MapMeasurement));
    }

    /// <summary>Apuntar medidas: si ya hay una fila de ese día, se sustituye.</summary>
    [HttpPost("measurements")]
    public async Task<ActionResult<BodyMeasurementDto>> SaveMeasurement(SaveBodyMeasurementDto dto)
    {
        if (!IsValidDate(dto.Date!.Value))
        {
            return BadRequest(new { error = "La fecha no puede ser futura." });
        }

        var userId = User.GetUserId();
        var measurement = await _context.BodyMeasurements
            .FirstOrDefaultAsync(m => m.UserId == userId && m.Date == dto.Date);

        if (measurement is null)
        {
            measurement = new BodyMeasurement { UserId = userId };
            _context.BodyMeasurements.Add(measurement);
        }

        Apply(measurement, dto);
        await _context.SaveChangesAsync();

        return Ok(MapMeasurement(measurement));
    }

    [HttpPut("measurements/{id}")]
    public async Task<ActionResult<BodyMeasurementDto>> UpdateMeasurement(int id, SaveBodyMeasurementDto dto)
    {
        if (!IsValidDate(dto.Date!.Value))
        {
            return BadRequest(new { error = "La fecha no puede ser futura." });
        }

        var userId = User.GetUserId();
        var measurement = await _context.BodyMeasurements
            .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

        if (measurement is null)
        {
            return NotFound();
        }

        if (await _context.BodyMeasurements.AnyAsync(m => m.UserId == userId && m.Date == dto.Date && m.Id != id))
        {
            return Conflict(new { error = "Ya hay medidas apuntadas ese día." });
        }

        Apply(measurement, dto);
        await _context.SaveChangesAsync();

        return Ok(MapMeasurement(measurement));
    }

    [HttpDelete("measurements/{id}")]
    public async Task<IActionResult> DeleteMeasurement(int id)
    {
        var userId = User.GetUserId();
        var measurement = await _context.BodyMeasurements
            .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

        if (measurement is null)
        {
            return NotFound();
        }

        _context.BodyMeasurements.Remove(measurement);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>Números calculados (IMC, % de grasa, calorías...) y la curva de peso.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<BodySummaryDto>> GetSummary()
    {
        var userId = User.GetUserId();
        var profile = await _context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        var measurements = await _context.BodyMeasurements.Where(m => m.UserId == userId).ToListAsync();

        return Ok(BodySummaryBuilder.Build(profile, measurements, Today()));
    }

    private DateOnly Today() => _clock.Today;

    // El servidor va en UTC: se admite "mañana" para no rechazar el hoy de zonas adelantadas
    private bool IsValidDate(DateOnly date) =>
        date >= new DateOnly(2000, 1, 1) && date <= Today().AddDays(1);

    private static void Apply(BodyMeasurement measurement, SaveBodyMeasurementDto dto)
    {
        measurement.Date = dto.Date!.Value;
        measurement.WeightKg = dto.WeightKg!.Value;
        measurement.WaistCm = dto.WaistCm;
        measurement.NeckCm = dto.NeckCm;
        measurement.HipCm = dto.HipCm;
        measurement.BodyFatPct = dto.BodyFatPct;
        measurement.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
    }

    private static UserProfileDto MapProfile(UserProfile? profile) => new()
    {
        Sex = profile?.Sex,
        BirthDate = profile?.BirthDate,
        HeightCm = profile?.HeightCm,
        ActivityLevel = profile?.ActivityLevel,
        Goal = profile?.Goal
    };

    private static BodyMeasurementDto MapMeasurement(BodyMeasurement m) => new()
    {
        Id = m.Id,
        Date = m.Date,
        WeightKg = m.WeightKg,
        WaistCm = m.WaistCm,
        NeckCm = m.NeckCm,
        HipCm = m.HipCm,
        BodyFatPct = m.BodyFatPct,
        Notes = m.Notes
    };
}
