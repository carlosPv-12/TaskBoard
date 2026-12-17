using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Mcp;

[McpServerToolType]
public class TimeTools(AppDbContext context, TimeService time, MadridClock clock)
{
    [McpServerTool(Name = "tiempo_empezar", Title = "Empezar el cronómetro", ReadOnly = false, Destructive = false)]
    [RequiresScope(ApiScopes.TimeWrite)]
    [Description("Arranca el cronómetro de una tarea (externalKey o id), un bloque de hoy o un área. " +
                 "Solo hay uno: si había otro se para y se avisa.")]
    public async Task<string> Start(
        ClaimsPrincipal user,
        [Description("externalKey o id de la tarea")] string? tarea = null,
        [Description("Id del bloque, de dia_obtener")] int? bloque = null,
        [Description("Nombre del área")] string? area = null)
    {
        var userId = user.GetUserId();
        var result = await time.StartAsync(userId, await TaskIdAsync(userId, tarea), bloque,
            await AreaIdAsync(userId, area), EntrySource.Claude);

        var stopped = result.Stopped.Count > 0 ? $" He parado «{string.Join("», «", result.Stopped)}»." : "";
        return $"Cronómetro en marcha: «{result.Title}».{stopped}";
    }

    [McpServerTool(Name = "tiempo_parar", Title = "Parar el cronómetro", ReadOnly = false, Destructive = false, Idempotent = true)]
    [RequiresScope(ApiScopes.TimeWrite)]
    [Description("Para el cronómetro. Después pregunta al usuario si marca el bloque o la tarea como hechos; " +
                 "no lo hagas sin su confirmación.")]
    public async Task<string> Stop(ClaimsPrincipal user)
    {
        var result = await time.StopAsync(user.GetUserId());
        if (result is not { } stopped) return "No había ningún cronómetro en marcha.";

        var minutes = (int)(stopped.Entry.StoppedAt!.Value - stopped.Entry.StartedAt).TotalMinutes;
        var block = stopped.Entry.DayBlockId is { } id ? $" (bloque {id})" : "";
        return $"Parado «{stopped.Title}»{block}: {minutes} minutos. Pregunta si lo marca como hecho.";
    }

    [McpServerTool(Name = "tiempo_registrar", Title = "Apuntar tiempo ya hecho", ReadOnly = false, Destructive = false)]
    [RequiresScope(ApiScopes.TimeWrite)]
    [Description("Apunta un tramo terminado en una tarea, bloque o área. Horas de Madrid. " +
                 "Rechaza solapes, tramos de más de 8 h y finales en el futuro.")]
    public async Task<string> Register(
        ClaimsPrincipal user,
        [Description("HH:mm, o AAAA-MM-DDTHH:mm si no es hoy")] string inicio,
        [Description("HH:mm, o AAAA-MM-DDTHH:mm si no es hoy")] string fin,
        [Description("externalKey o id de la tarea")] string? tarea = null,
        int? bloque = null,
        string? area = null,
        string? nota = null)
    {
        var userId = user.GetUserId();
        var (start, end) = (Moment(inicio), Moment(fin));
        await time.RegisterAsync(userId,
            new RegisterTimeDto(await TaskIdAsync(userId, tarea), bloque, await AreaIdAsync(userId, area), start, end, nota),
            EntrySource.Claude);
        return $"Apuntado: {(int)(end - start).TotalMinutes} minutos.";
    }

    [McpServerTool(Name = "tiempo_resumen", Title = "Resumen de tiempo", ReadOnly = true)]
    [RequiresScope(ApiScopes.TasksRead)]
    [Description("Minutos dedicados por área (frente al objetivo semanal) y por tarea entre dos fechas.")]
    public async Task<object> Summary(
        ClaimsPrincipal user,
        [Description("AAAA-MM-DD")] DateOnly desde,
        [Description("AAAA-MM-DD, incluida")] DateOnly hasta)
    {
        var userId = user.GetUserId();
        var summary = await time.SummaryAsync(userId, desde, hasta);
        var areas = await AreaService.ListAsync(context, userId);
        var titles = await context.Tasks.Where(t => t.UserId == userId).ToDictionaryAsync(t => t.Id, t => t.Title);

        return new
        {
            desde,
            hasta,
            minutosTotales = summary.Total / 60,
            areas = areas.Select(a => new
            {
                area = a.Name,
                minutos = summary.ByArea.GetValueOrDefault(a.Id) / 60,
                objetivoSemanalMinutos = a.WeeklyGoalMinutes
            }),
            tareas = summary.ByTask.OrderByDescending(t => t.Value)
                .Select(t => new { titulo = titles.GetValueOrDefault(t.Key), minutos = t.Value / 60 })
        };
    }

    private DateTime Moment(string value)
    {
        value = value.Trim();
        if (TimeOnly.TryParseExact(value, ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return clock.Today.ToDateTime(time);
        if (DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var full))
            return full;
        throw new RuleException($"«{value}» no es una hora válida (HH:mm o AAAA-MM-DDTHH:mm).");
    }

    private async Task<int?> TaskIdAsync(int userId, string? reference)
    {
        if (reference is null) return null;
        var id = int.TryParse(reference, out var number) ? number : 0;
        var task = await context.Tasks.AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId && (t.ExternalKey == reference || t.Id == id));
        return task?.Id ?? throw new RuleException($"No encuentro la tarea «{reference}».");
    }

    private async Task<int?> AreaIdAsync(int userId, string? name) =>
        name is null ? null : (await AreaService.FindAsync(context, userId, name)).Id;
}
