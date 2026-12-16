using TaskBoard.Api.Services;

namespace TaskBoard.Api.Dtos;

/// <summary>Cada dato es null si faltan medidas o perfil para calcularlo.</summary>
public class BodySummaryDto
{
    public decimal? WeightKg { get; set; }
    public DateOnly? WeightDate { get; set; }
    public decimal? WeightChangeKg { get; set; }
    public DateOnly? WeightChangeSince { get; set; }
    public decimal? Bmi { get; set; }
    public decimal? BodyFatPct { get; set; }
    public BodyFatSource? BodyFatSource { get; set; }
    public DateOnly? BodyFatDate { get; set; }
    public decimal? LeanMassKg { get; set; }
    public decimal? Ffmi { get; set; }
    public int? Age { get; set; }
    public int? RestingKcal { get; set; }
    public int? MaintenanceKcal { get; set; }
    public List<WeightPointDto> WeightTrend { get; set; } = new();
}

public class WeightPointDto
{
    public DateOnly Date { get; set; }
    public decimal WeightKg { get; set; }
    public decimal Average7 { get; set; }
}
