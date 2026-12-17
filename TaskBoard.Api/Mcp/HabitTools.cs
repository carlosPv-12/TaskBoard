using System.ComponentModel;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Data;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Mcp;

[McpServerToolType]
public class HabitTools(AppDbContext context, MadridClock clock)
{
    [McpServerTool(Name = "habitos_semana", Title = "Hábitos de la semana", ReadOnly = true)]
    [RequiresScope(ApiScopes.HabitsRead)]
    [Description("Hábitos con lo cumplido esta semana (lunes a domingo), si están marcados hoy y su racha.")]
    public async Task<object> Week(ClaimsPrincipal user)
    {
        var userId = user.GetUserId();
        var today = clock.Today;
        var weekStart = HabitProgress.StartOfWeek(today);
        var habits = await context.Habits
            .AsNoTracking()
            .Where(h => h.UserId == userId)
            .Include(h => h.Logs)
            .OrderBy(h => h.SortOrder).ThenBy(h => h.Id)
            .ToListAsync();

        return habits.Select(h =>
        {
            var created = DateOnly.FromDateTime(clock.ToLocal(h.CreatedAt));
            var done = h.Logs.Where(l => l.Completed).Select(l => l.Date).ToHashSet();
            var progress = HabitProgress.Calculate(h.TimesPerWeek, created, today, done);
            return new
            {
                nombre = h.Name,
                vecesPorSemana = h.TimesPerWeek,
                hechasEstaSemana = done.Count(d => d >= weekStart && d <= today),
                marcadoHoy = done.Contains(today),
                racha = progress.CurrentStreak,
                unidadRacha = progress.StreakUnit == "days" ? "días" : "semanas"
            };
        }).ToList();
    }

    [McpServerTool(Name = "habitos_marcar", Title = "Marcar un hábito", ReadOnly = false, Destructive = false, Idempotent = true)]
    [RequiresScope(ApiScopes.HabitsWrite)]
    [Description("Marca un hábito como hecho (o lo desmarca). Solo llama a esta herramienta cuando el usuario " +
                 "haya confirmado explícitamente que lo ha hecho; si no, pregúntale antes.")]
    public async Task<string> Mark(
        ClaimsPrincipal user,
        [Description("Nombre del hábito")] string habito,
        [Description("Día, AAAA-MM-DD. Por defecto hoy")] DateOnly? fecha = null,
        [Description("false para desmarcarlo")] bool hecho = true)
    {
        var date = fecha ?? clock.Today;
        if (date > clock.Today) throw new McpException("No se puede marcar un día futuro.");

        var found = await FindAsync(user.GetUserId(), habito)
            ?? throw new McpException($"No hay ningún hábito llamado «{habito}».");

        var log = await context.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == found.Id && l.Date == date);
        if (log is null) context.HabitLogs.Add(new HabitLog { HabitId = found.Id, Date = date, Completed = hecho });
        else log.Completed = hecho;
        await context.SaveChangesAsync();

        return $"«{found.Name}» {(hecho ? "marcado" : "desmarcado")} el {date:yyyy-MM-dd}.";
    }

    [McpServerTool(Name = "habitos_guardar", Title = "Crear o cambiar un hábito", ReadOnly = false, Destructive = false, Idempotent = true)]
    [RequiresScope(ApiScopes.HabitsWrite)]
    [Description("Crea un hábito o, si ya existe uno con ese nombre, cambia su objetivo semanal o su nombre.")]
    public async Task<string> Save(
        ClaimsPrincipal user,
        [Description("Nombre actual del hábito, o el del nuevo")] string nombre,
        [Description("Objetivo de veces por semana (1-7)")] int? vecesPorSemana = null,
        [Description("Nombre nuevo, para renombrarlo")] string? nuevoNombre = null)
    {
        if (vecesPorSemana is < 1 or > 7) throw new McpException("Las veces por semana van de 1 a 7.");

        var userId = user.GetUserId();
        var habit = await FindAsync(userId, nombre);
        var finalName = (nuevoNombre ?? habit?.Name ?? nombre).Trim();
        // Los mismos límites que el formulario de la app
        if (finalName.Length is < 3 or > 100) throw new McpException("El nombre debe tener entre 3 y 100 letras.");

        var other = await FindAsync(userId, finalName);
        if (other is not null && other.Id != habit?.Id) throw new McpException($"Ya existe un hábito llamado «{other.Name}».");

        if (habit is null)
        {
            var maxOrder = await context.Habits.Where(h => h.UserId == userId).Select(h => (int?)h.SortOrder).MaxAsync() ?? -1;
            habit = new Habit { UserId = userId, SortOrder = maxOrder + 1, CreatedAt = clock.UtcNow };
            context.Habits.Add(habit);
        }

        habit.Name = finalName;
        habit.TimesPerWeek = vecesPorSemana ?? habit.TimesPerWeek;
        await context.SaveChangesAsync();

        return $"Guardado «{habit.Name}», {habit.TimesPerWeek} veces por semana.";
    }

    private async Task<Habit?> FindAsync(int userId, string name)
    {
        var wanted = ExerciseClassifier.Normalize(name);
        return (await context.Habits.Where(h => h.UserId == userId).ToListAsync())
            .FirstOrDefault(h => ExerciseClassifier.Normalize(h.Name) == wanted);
    }
}
