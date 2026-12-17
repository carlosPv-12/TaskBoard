using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

/// <summary>Ajustes → Conexiones. Solo con sesión normal: un token no puede crear ni revocar tokens.</summary>
[ApiController]
[Route("api/tokens")]
[Authorize]
public class ApiTokensController(AppDbContext context, ApiTokenService tokens, MadridClock clock) : ControllerBase
{
    private const int MaxActiveTokens = 10;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ApiTokenDto>>> GetAll()
    {
        var userId = User.GetUserId();
        var list = await context.ApiTokens
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        return Ok(list.Select(t => Map(t, new ApiTokenDto())));
    }

    [HttpPost]
    public async Task<ActionResult<CreatedApiTokenDto>> Create(CreateApiTokenDto dto)
    {
        if (!ApiTokenService.AllowedDays.Contains(dto.Days))
            return BadRequest(new { error = "La caducidad debe ser de 30, 90 o 365 días." });
        if (dto.Scopes.Count == 0 || dto.Scopes.Any(s => !ApiScopes.All.Contains(s)))
            return BadRequest(new { error = "Elige permisos de la lista." });
        if (dto.Scopes.Contains(ApiScopes.AppPublish) && dto.Days > ApiTokenService.MaxPublishDays)
            return BadRequest(new { error = "Un token para publicar la app dura como mucho 30 días." });
        if (dto.Name.Trim().Length < 2)
            return BadRequest(new { error = "Pon un nombre al token." });

        var userId = User.GetUserId();
        var now = clock.UtcNow;
        var active = await context.ApiTokens
            .CountAsync(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now);
        if (active >= MaxActiveTokens)
            return BadRequest(new { error = $"Ya tienes {MaxActiveTokens} tokens activos. Revoca alguno." });

        var (entity, token) = await tokens.CreateAsync(userId, dto.Name, dto.Scopes, dto.Days);
        return Ok(Map(entity, new CreatedApiTokenDto { Token = token }));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Revoke(int id)
    {
        var userId = User.GetUserId();
        var token = await context.ApiTokens.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);
        if (token is null) return NotFound();

        token.RevokedAt ??= clock.UtcNow;
        await context.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Uso de los últimos 7 días, lo más reciente primero.</summary>
    [HttpGet("usage")]
    public async Task<ActionResult<IEnumerable<ApiAuditEntryDto>>> Usage()
    {
        var userId = User.GetUserId();
        var since = clock.UtcNow.AddDays(-7);

        return Ok(await context.ApiAuditLogs
            .Where(a => a.ApiToken!.UserId == userId && a.At >= since)
            .OrderByDescending(a => a.At)
            .Take(100)
            .Select(a => new ApiAuditEntryDto
            {
                At = a.At, TokenName = a.ApiToken!.Name, Tool = a.Tool, Success = a.Success, DurationMs = a.DurationMs
            })
            .ToListAsync());
    }

    private static T Map<T>(ApiToken token, T dto) where T : ApiTokenDto
    {
        dto.Id = token.Id;
        dto.Name = token.Name;
        dto.Prefix = token.Prefix;
        dto.Scopes = token.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        dto.CreatedAt = token.CreatedAt;
        dto.ExpiresAt = token.ExpiresAt;
        dto.LastUsedAt = token.LastUsedAt;
        dto.RevokedAt = token.RevokedAt;
        return dto;
    }
}
