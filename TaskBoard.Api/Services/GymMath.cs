namespace TaskBoard.Api.Services;

public static class GymMath
{
    /// <summary>
    /// Máximo que podrías levantar una vez (fórmula de Epley): carga × (1 + reps ÷ 30).
    /// Solo se fía de series de hasta 12 repeticiones; null si no hay carga.
    /// </summary>
    public static decimal? Epley(decimal? load, int? reps)
    {
        if (load is not > 0 || reps is not (>= 1 and <= 12)) return null;

        return Math.Round(reps == 1 ? load.Value : load.Value * (1 + reps.Value / 30m), 2);
    }

    /// <summary>Lunes de la semana de la fecha.</summary>
    public static DateOnly WeekStart(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
