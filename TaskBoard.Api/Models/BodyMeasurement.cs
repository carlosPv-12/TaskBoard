namespace TaskBoard.Api.Models;

/// <summary>Medidas de un día (como mucho una fila por usuario y fecha).</summary>
public class BodyMeasurement
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public DateOnly Date { get; set; }
    public decimal WeightKg { get; set; }
    public decimal? WaistCm { get; set; }
    public decimal? NeckCm { get; set; }
    public decimal? HipCm { get; set; }

    /// <summary>% de grasa leído de una báscula; si está, manda sobre el método de la Marina.</summary>
    public decimal? BodyFatPct { get; set; }
    public string? Notes { get; set; }
}
