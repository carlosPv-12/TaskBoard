namespace TaskBoard.Api.Models;

/// <summary>El diseño de la pantalla de Inicio: el mismo en la web y en el móvil.</summary>
public class UserDashboard
{
    public int UserId { get; set; }
    public User? User { get; set; }
    public string LayoutJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}
