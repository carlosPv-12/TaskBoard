using System.ComponentModel.DataAnnotations;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

/// <summary>Sirve para leer y para guardar el perfil (se sustituye entero).</summary>
public class UserProfileDto
{
    public Sex? Sex { get; set; }

    public DateOnly? BirthDate { get; set; }

    [Range(100, 250, ErrorMessage = "La altura debe estar entre 100 y 250 cm.")]
    public decimal? HeightCm { get; set; }

    [Range(1, 5, ErrorMessage = "El nivel de actividad va de 1 a 5.")]
    public int? ActivityLevel { get; set; }

    public FitnessGoal? Goal { get; set; }
}
