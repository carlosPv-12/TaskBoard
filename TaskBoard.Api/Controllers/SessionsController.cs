using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

/// <summary>Dispositivos con la sesión abierta. Solo con sesión de la app (no con tokens personales).</summary>
[ApiController]
[Route("api/sessions")]
[Authorize]
public class SessionsController(AppDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<SessionsDto> Get()
    {
        var userId = User.GetUserId();
        var now = DateTime.UtcNow;
        var current = SessionInfo.DeviceId(Request);

        var active = await context.RefreshTokens.AsNoTracking()
            .Where(r => r.UserId == userId && r.RevokedAt == null && r.ExpiresAt > now)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var devices = active
            .GroupBy(r => r.DeviceId ?? $"sin-{r.Id}")
            .Select(g => g.First())
            .Select(r => new SessionDeviceDto(
                r.Id, r.DeviceName ?? "Sesión anterior", SessionInfo.Short(r.DeviceId), r.CreatedAt,
                r.DeviceId is not null && r.DeviceId == current))
            .ToList();

        var events = await context.SecurityEvents.AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.At)
            .Take(20)
            .Select(e => new SecurityEventDto(e.At, e.Type, e.Device, e.Ip))
            .ToListAsync();

        return new SessionsDto(devices, events);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Close(int id)
    {
        var userId = User.GetUserId();
        var token = await context.RefreshTokens.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
        if (token is null) return NotFound();

        await SessionInfo.CloseAsync(context, token, DateTime.UtcNow);
        return NoContent();
    }

    [HttpPost("close-all")]
    public async Task<IActionResult> CloseAll()
    {
        await SessionInfo.CloseAllAsync(context, User.GetUserId(), DateTime.UtcNow);
        await context.SaveChangesAsync();
        return NoContent();
    }
}
