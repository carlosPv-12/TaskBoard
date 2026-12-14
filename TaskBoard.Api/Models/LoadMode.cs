namespace TaskBoard.Api.Models;

/// <summary>Cómo se convierte lo que apuntas en carga efectiva (ver Services/LoadCalculator).</summary>
public enum LoadMode
{
    /// <summary>Barra, máquina o polea: apuntas los kg totales.</summary>
    External = 0,

    /// <summary>Mancuernas: apuntas los kg de una.</summary>
    PerHand = 1,

    /// <summary>Dominadas, fondos, flexiones: apuntas el lastre (negativo = asistencia).</summary>
    Bodyweight = 2,

    /// <summary>Rueda abdominal, dead bug...: sin carga, solo repeticiones.</summary>
    RepsOnly = 3
}
