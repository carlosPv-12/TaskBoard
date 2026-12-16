using System.ComponentModel.DataAnnotations;

namespace TaskBoard.Api.Dtos;

public class SaveBodyMeasurementDto
{
    [Required]
    public DateOnly? Date { get; set; }

    [Required]
    [Range(30, 300, ErrorMessage = "El peso debe estar entre 30 y 300 kg.")]
    public decimal? WeightKg { get; set; }

    [Range(40, 250, ErrorMessage = "La cintura debe estar entre 40 y 250 cm.")]
    public decimal? WaistCm { get; set; }

    [Range(20, 80, ErrorMessage = "El cuello debe estar entre 20 y 80 cm.")]
    public decimal? NeckCm { get; set; }

    [Range(50, 250, ErrorMessage = "La cadera debe estar entre 50 y 250 cm.")]
    public decimal? HipCm { get; set; }

    [Range(2, 70, ErrorMessage = "El % de grasa debe estar entre 2 y 70.")]
    public decimal? BodyFatPct { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }
}
