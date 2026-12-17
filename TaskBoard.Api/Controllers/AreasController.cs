using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Data;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/areas")]
[Authorize]
public class AreasController(AppDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok((await AreaService.ListAsync(context, User.GetUserId()))
            .Select(a => new { a.Id, a.Name, a.Color, a.Icon, a.WeeklyGoalMinutes }));
}
