using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Junta el perfil y el historial en los números de la pantalla "Mi cuerpo".</summary>
public static class BodySummaryBuilder
{
    public static BodySummaryDto Build(UserProfile? profile, IEnumerable<BodyMeasurement> measurements, DateOnly today)
    {
        var ordered = measurements.OrderBy(m => m.Date).ToList();

        var summary = new BodySummaryDto
        {
            WeightTrend = BodyMetrics
                .WeightTrend(ordered.Select(m => (m.Date, m.WeightKg)).ToList())
                .Select(p => new WeightPointDto { Date = p.Date, WeightKg = p.WeightKg, Average7 = p.Average7 })
                .ToList()
        };

        if (ordered.Count == 0) return summary;

        var latest = ordered[^1];
        summary.WeightKg = latest.WeightKg;
        summary.WeightDate = latest.Date;

        // Cambio en 30 días: contra la última medición de hace 30 días o más; si no hay, contra la primera
        var limit = latest.Date.AddDays(-30);
        var reference = ordered.LastOrDefault(m => m.Date <= limit) ?? ordered[0];
        if (reference.Date < latest.Date)
        {
            summary.WeightChangeKg = latest.WeightKg - reference.WeightKg;
            summary.WeightChangeSince = reference.Date;
        }

        var height = profile?.HeightCm;
        if (height is not null)
        {
            summary.Bmi = BodyMetrics.Bmi(latest.WeightKg, height.Value);
        }

        // % de grasa: la medición más reciente de la que se pueda sacar (la báscula manda sobre la cinta)
        for (var i = ordered.Count - 1; i >= 0; i--)
        {
            var m = ordered[i];
            var (fat, source) = BodyFatOf(m, profile);
            if (fat is null) continue;

            summary.BodyFatPct = fat;
            summary.BodyFatSource = source;
            summary.BodyFatDate = m.Date;
            summary.LeanMassKg = BodyMetrics.LeanMass(m.WeightKg, fat.Value);
            if (height is not null)
            {
                summary.Ffmi = BodyMetrics.NormalizedFfmi(summary.LeanMassKg.Value, height.Value);
            }
            break;
        }

        if (profile is { Sex: not null, BirthDate: not null, HeightCm: not null })
        {
            summary.Age = BodyMetrics.Age(profile.BirthDate.Value, today);
            summary.RestingKcal = BodyMetrics.RestingKcal(
                profile.Sex.Value, latest.WeightKg, profile.HeightCm.Value, summary.Age.Value);

            if (profile.ActivityLevel is not null)
            {
                summary.MaintenanceKcal =
                    BodyMetrics.MaintenanceKcal(summary.RestingKcal.Value, profile.ActivityLevel.Value);
            }
        }

        return summary;
    }

    private static (decimal? Fat, BodyFatSource? Source) BodyFatOf(BodyMeasurement m, UserProfile? profile)
    {
        if (m.BodyFatPct is not null) return (m.BodyFatPct, Services.BodyFatSource.Scale);

        if (profile is not { Sex: not null, HeightCm: not null } || m.WaistCm is null || m.NeckCm is null)
            return (null, null);

        var navy = BodyMetrics.NavyBodyFat(
            profile.Sex.Value, profile.HeightCm.Value, m.WaistCm.Value, m.NeckCm.Value, m.HipCm);

        return navy is null ? (null, null) : (navy, Services.BodyFatSource.Navy);
    }
}
