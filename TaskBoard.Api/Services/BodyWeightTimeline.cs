using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;

namespace TaskBoard.Api.Services;

/// <summary>Cuánto pesabas en una fecha, según las mediciones.</summary>
public class BodyWeightTimeline
{
    private readonly List<(DateOnly Date, decimal WeightKg)> _points;

    public BodyWeightTimeline(IEnumerable<(DateOnly Date, decimal WeightKg)> points)
    {
        _points = points.OrderBy(p => p.Date).ToList();
    }

    /// <summary>
    /// La última medición de ese día o anterior; si no la hay, la primera posterior.
    /// Null si no hay ninguna medición.
    /// </summary>
    public decimal? On(DateOnly date)
    {
        if (_points.Count == 0) return null;

        var index = _points.FindLastIndex(p => p.Date <= date);
        return _points[Math.Max(index, 0)].WeightKg;
    }

    public static async Task<BodyWeightTimeline> ForUserAsync(AppDbContext context, int userId)
    {
        var points = await context.BodyMeasurements
            .Where(m => m.UserId == userId)
            .Select(m => new { m.Date, m.WeightKg })
            .ToListAsync();

        return new BodyWeightTimeline(points.Select(p => (p.Date, p.WeightKg)));
    }
}
