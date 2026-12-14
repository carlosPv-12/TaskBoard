using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>De dónde sale el % de grasa que se muestra.</summary>
public enum BodyFatSource
{
    Scale = 0,
    Navy = 1
}

/// <summary>Fórmulas del cuerpo. Funciones puras: sin base de datos, para poder probarlas.</summary>
public static class BodyMetrics
{
    private static readonly double[] ActivityFactors = [1.2, 1.375, 1.55, 1.725, 1.9];

    /// <summary>Índice de masa corporal: peso ÷ altura².</summary>
    public static decimal Bmi(decimal weightKg, decimal heightCm)
    {
        var meters = heightCm / 100m;
        return Math.Round(weightKg / (meters * meters), 1);
    }

    /// <summary>
    /// % de grasa por el método de la Marina de EE. UU. (medidas en cm).
    /// Null si faltan medidas o el resultado no es creíble (cinta mal puesta).
    /// </summary>
    public static decimal? NavyBodyFat(Sex sex, decimal heightCm, decimal waistCm, decimal neckCm, decimal? hipCm)
    {
        if (sex == Sex.Female && hipCm is null) return null;

        var girth = sex == Sex.Male
            ? (double)(waistCm - neckCm)
            : (double)(waistCm + hipCm!.Value - neckCm);

        if (girth <= 0 || heightCm <= 0) return null;

        var height = Math.Log10((double)heightCm);
        var density = sex == Sex.Male
            ? 1.0324 - 0.19077 * Math.Log10(girth) + 0.15456 * height
            : 1.29579 - 0.35004 * Math.Log10(girth) + 0.22100 * height;

        var fat = 495 / density - 450;

        return fat is < 2 or > 70 ? null : Math.Round((decimal)fat, 1);
    }

    /// <summary>Peso sin la grasa.</summary>
    public static decimal LeanMass(decimal weightKg, decimal bodyFatPct) =>
        Math.Round(weightKg * (1 - bodyFatPct / 100m), 1);

    /// <summary>Índice de masa libre de grasa, ajustado a una altura de 1,80 m.</summary>
    public static decimal NormalizedFfmi(decimal leanMassKg, decimal heightCm)
    {
        var meters = heightCm / 100m;
        return Math.Round(leanMassKg / (meters * meters) + 6.1m * (1.8m - meters), 1);
    }

    /// <summary>Gasto en reposo en kcal (Mifflin-St Jeor).</summary>
    public static int RestingKcal(Sex sex, decimal weightKg, decimal heightCm, int age)
    {
        var kcal = 10m * weightKg + 6.25m * heightCm - 5m * age + (sex == Sex.Male ? 5 : -161);
        return (int)Math.Round(kcal);
    }

    public static int MaintenanceKcal(int restingKcal, int activityLevel) =>
        (int)Math.Round(restingKcal * ActivityFactors[Math.Clamp(activityLevel, 1, 5) - 1]);

    public static int Age(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        return birthDate > today.AddYears(-age) ? age - 1 : age;
    }

    /// <summary>
    /// Media de las mediciones de los 7 días que terminan en cada fecha (suaviza el agua y la comida).
    /// Espera la lista ordenada por fecha.
    /// </summary>
    public static List<(DateOnly Date, decimal WeightKg, decimal Average7)> WeightTrend(
        IReadOnlyList<(DateOnly Date, decimal WeightKg)> ordered) =>
        ordered
            .Select(point =>
            {
                var from = point.Date.AddDays(-6);
                var window = ordered.Where(p => p.Date >= from && p.Date <= point.Date);
                return (point.Date, point.WeightKg, Math.Round(window.Average(p => p.WeightKg), 2));
            })
            .ToList();
}
