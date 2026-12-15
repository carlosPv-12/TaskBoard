using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Marca solo el hábito del gimnasio al terminar un entreno. No guarda: lo hace quien llama.</summary>
public static class HabitAutoCheck
{
    public const string DefaultHabitName = "Gimnasio";

    public static async Task MarkAsync(AppDbContext context, int userId, DateOnly date)
    {
        var configured = await context.UserProfiles
            .Where(p => p.UserId == userId)
            .Select(p => p.GymHabitId)
            .FirstOrDefaultAsync();

        // 0 = el usuario no quiere que se marque ninguno
        if (configured == 0) return;

        var habit = configured is > 0
            ? await context.Habits.FirstOrDefaultAsync(h => h.Id == configured && h.UserId == userId)
            : null;

        habit ??= (await context.Habits.Where(h => h.UserId == userId).ToListAsync())
            .FirstOrDefault(h => string.Equals(h.Name.Trim(), DefaultHabitName, StringComparison.OrdinalIgnoreCase));

        if (habit is null) return;

        var log = await context.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == habit.Id && l.Date == date);

        if (log is null)
        {
            context.HabitLogs.Add(new HabitLog { HabitId = habit.Id, Date = date, Completed = true });
        }
        else
        {
            log.Completed = true;
        }
    }
}
