using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;
using TaskBoard.Api.Services.Brain;

namespace TaskBoard.Api.Controllers;

/// <summary>Sesión normal, o un token personal con el permiso brain que toque.</summary>
[ApiController]
[Route("api/brain")]
[Authorize(AuthenticationSchemes = "Bearer," + ApiTokenAuthenticationHandler.SchemeName)]
[EnableRateLimiting("mcp")]
public class BrainController(
    BrainAccess access,
    BrainQueryService query,
    BrainCaptureService captures,
    BrainSynchronizer synchronizer,
    BrainSyncState sync,
    MadridClock clock,
    AppDbContext context) : ControllerBase
{
    private const string Read = "brain:read";
    private const string Write = "brain:write";

    [HttpGet("status")]
    [BrainScope(Read)]
    public async Task<BrainOverviewDto> Status()
    {
        if (!await access.AllowedAsync(User.GetUserId())) return new(false, null, false, null);
        return new(true, sync.LastSync, sync.Failing, await query.GetStatusAsync());
    }

    [HttpGet("search")]
    [BrainScope(Read)]
    public async Task<ActionResult<List<BrainSearchResultDto>>> Search([FromQuery] string? q)
    {
        if (!await access.AllowedAsync(User.GetUserId())) return NotFound();
        return await query.SearchAsync(q?.Length > 200 ? q[..200] : q);
    }

    [HttpGet("note")]
    [BrainScope(Read)]
    public async Task<ActionResult<BrainNoteDto>> Note([FromQuery] string? path)
    {
        if (!await access.AllowedAsync(User.GetUserId())) return NotFound();
        var note = await query.GetNoteAsync(path);
        if (note is null) return NotFound();

        var links = JsonSerializer.Deserialize<List<string>>(note.Links) ?? [];
        var resolved = await query.ResolveLinksAsync(links);
        return new BrainNoteDto(note.Path, note.Title, note.Content, note.UpdatedAt, resolved);
    }

    [HttpGet("captures")]
    [BrainScope(Read)]
    public async Task<ActionResult<List<BrainCaptureDto>>> Captures()
    {
        if (!await access.AllowedAsync(User.GetUserId())) return NotFound();
        return await captures.ListAsync(User.GetUserId());
    }

    [HttpPost("captures")]
    [BrainScope(Write)]
    public async Task<ActionResult<BrainCaptureDto>> Capture(SaveCaptureDto dto, CancellationToken cancellationToken)
    {
        if (!await access.AllowedAsync(User.GetUserId())) return NotFound();
        try
        {
            var source = User.HasClaim(c => c.Type == ApiTokenAuthenticationHandler.TokenIdClaim)
                ? "claude-conector"
                : "taskboard";
            return await captures.CaptureAsync(
                User.GetUserId(), dto.Text, dto.Type, dto.Link, source, dto.ClientId, cancellationToken);
        }
        catch (RuleException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (BrainUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = ex.Message });
        }
    }

    /// <summary>Sincronizar ya: como mucho una vez por minuto.</summary>
    [HttpPost("sync")]
    [BrainScope(Write)]
    public async Task<IActionResult> Sync(CancellationToken cancellationToken)
    {
        if (!await access.AllowedAsync(User.GetUserId())) return NotFound();
        if (sync.LastManual is { } last && clock.UtcNow - last < TimeSpan.FromMinutes(1))
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = "Espera un minuto antes de volver a sincronizar." });
        sync.LastManual = clock.UtcNow;

        try
        {
            await synchronizer.SyncAsync(cancellationToken);
            return NoContent();
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "No se ha podido leer GitHub." });
        }
    }

    /// <summary>Un token necesita el permiso, y su uso queda registrado. La sesión normal lo tiene todo.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    private sealed class BrainScopeAttribute(string scope) : Attribute, IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var user = context.HttpContext.User;
            if (!int.TryParse(user.FindFirst(ApiTokenAuthenticationHandler.TokenIdClaim)?.Value, out var tokenId))
            {
                await next();
                return;
            }

            var watch = Stopwatch.StartNew();
            var success = false;
            if (!user.HasClaim(ApiTokenAuthenticationHandler.ScopeClaim, scope))
                context.Result = new ObjectResult(new { error = $"Este token no tiene permiso {scope}." })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
            else
                success = (await next()).Exception is null;

            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            db.ApiAuditLogs.Add(new ApiAuditLog
            {
                ApiTokenId = tokenId,
                At = context.HttpContext.RequestServices.GetRequiredService<MadridClock>().UtcNow,
                Tool = $"rest:brain/{context.ActionDescriptor.RouteValues["action"]?.ToLowerInvariant()}",
                Success = success,
                DurationMs = (int)watch.ElapsedMilliseconds
            });
            await db.SaveChangesAsync();
        }
    }
}
