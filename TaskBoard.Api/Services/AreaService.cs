using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

public static class AreaService
{
    /// <summary>Las áreas de serie. «Personal» no cuenta como estudio.</summary>
    private static readonly (string Name, string Color, string Icon)[] Defaults =
    [
        ("Ciberseguridad", "#e5484d", "shield"),
        ("Programación", "#3e63dd", "code"),
        ("IA", "#8e4ec6", "smart_toy"),
        ("Inglés", "#12a594", "translate"),
        ("Portfolio", "#f76b15", "work"),
        ("Arquitectura", "#978365", "architecture"),
        ("Dinero", "#30a46c", "payments"),
        ("Personal", "#8b8d98", "person")
    ];

    public const string PersonalName = "Personal";

    /// <summary>Las áreas del usuario; la primera vez se crean las de serie.</summary>
    public static async Task<List<Area>> ListAsync(AppDbContext context, int userId)
    {
        var areas = await context.Areas.Where(a => a.UserId == userId).OrderBy(a => a.SortOrder).ToListAsync();
        if (areas.Count > 0) return areas;

        areas = Defaults
            .Select((d, i) => new Area { UserId = userId, Name = d.Name, Color = d.Color, Icon = d.Icon, SortOrder = i })
            .ToList();
        context.Areas.AddRange(areas);
        await context.SaveChangesAsync();
        return areas;
    }

    /// <summary>Busca un área por nombre, sin tildes ni mayúsculas.</summary>
    public static async Task<Area> FindAsync(AppDbContext context, int userId, string name)
    {
        var areas = await ListAsync(context, userId);
        var wanted = ExerciseClassifier.Normalize(name);
        return areas.FirstOrDefault(a => ExerciseClassifier.Normalize(a.Name) == wanted)
            ?? throw new RuleException($"No existe el área «{name}». Hay: {string.Join(", ", areas.Select(a => a.Name))}.");
    }
}
