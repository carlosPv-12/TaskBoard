namespace TaskBoard.Api.Dtos;

public class BodyMeasurementDto
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal WeightKg { get; set; }
    public decimal? WaistCm { get; set; }
    public decimal? NeckCm { get; set; }
    public decimal? HipCm { get; set; }
    public decimal? BodyFatPct { get; set; }
    public string? Notes { get; set; }
}
