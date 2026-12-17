using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Guarda y valida el diseño de Inicio.</summary>
public class DashboardService(AppDbContext context, MadridClock clock)
{
    public const int Version = 1;
    public const int MaxWidgets = 20;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Tipos conocidos y los tamaños que admite cada uno (el primero es el de serie).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Catalog = new Dictionary<string, string[]>
    {
        ["today"] = ["L", "M"],
        ["timer"] = ["M", "S"],
        ["gym"] = ["M", "S", "L"],
        ["habits"] = ["M", "S"],
        ["tasks"] = ["M", "L"],
        ["plan"] = ["M", "L"],
        ["body"] = ["S", "M"],
        ["brain"] = ["M"],
        ["ask"] = ["S"]
    };

    public static DashboardLayoutDto Default() => new(Version,
    [
        new("today", "today", "L"),
        new("gym", "gym", "M"),
        new("habits", "habits", "M"),
        new("tasks", "tasks", "M"),
        new("plan", "plan", "M"),
        new("ask", "ask", "S"),
        new("body", "body", "S")
    ]);

    public async Task<DashboardLayoutDto> GetAsync(int userId)
    {
        var saved = await context.UserDashboards.AsNoTracking().FirstOrDefaultAsync(d => d.UserId == userId);
        if (saved is null) return Default();

        try
        {
            var layout = JsonSerializer.Deserialize<DashboardLayoutDto>(saved.LayoutJson, Json);
            return layout?.Widgets is null ? Default() : Clean(layout);
        }
        catch (JsonException)
        {
            return Default();
        }
    }

    public async Task<DashboardLayoutDto> SaveAsync(int userId, DashboardLayoutDto layout)
    {
        if (layout.Version != Version) throw new RuleException("Ese formato de diseño no es compatible.");
        if (layout.Widgets is null) throw new RuleException("Falta la lista de widgets.");
        if (layout.Widgets.Count > MaxWidgets) throw new RuleException($"Como mucho {MaxWidgets} widgets.");

        var clean = Clean(layout);
        var saved = await context.UserDashboards.FirstOrDefaultAsync(d => d.UserId == userId);
        if (saved is null) context.UserDashboards.Add(saved = new UserDashboard { UserId = userId });
        saved.LayoutJson = JsonSerializer.Serialize(clean, Json);
        saved.UpdatedAt = clock.UtcNow;
        await context.SaveChangesAsync();
        return clean;
    }

    /// <summary>
    /// Ignora los tipos desconocidos (de una versión más nueva de la app) y los repetidos,
    /// y ajusta al de serie los tamaños que ese widget no admite.
    /// </summary>
    private static DashboardLayoutDto Clean(DashboardLayoutDto layout)
    {
        var ids = new HashSet<string>();
        var widgets = layout.Widgets
            .Where(w => w is { Id.Length: > 0 and <= 40, Type: not null }
                && Catalog.ContainsKey(w.Type) && ids.Add(w.Id))
            .Take(MaxWidgets)
            .Select(w => w with
            {
                Size = Catalog[w.Type].Contains(w.Size) ? w.Size : Catalog[w.Type][0],
                Settings = w.Type == "tasks" && w.Settings?.AreaId is not null ? w.Settings : null
            })
            .ToList();
        return new DashboardLayoutDto(Version, widgets);
    }
}
