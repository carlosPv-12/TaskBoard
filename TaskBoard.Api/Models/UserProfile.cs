namespace TaskBoard.Api.Models;

/// <summary>Sexo biológico: solo se usa en las fórmulas (Marina, Mifflin).</summary>
public enum Sex
{
    Male = 0,
    Female = 1
}

public enum FitnessGoal
{
    GainMuscle = 0,
    Maintain = 1,
    LoseFat = 2
}

/// <summary>Datos fijos del cuerpo (uno por usuario). Todo es opcional: se calcula lo que se pueda.</summary>
public class UserProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public Sex? Sex { get; set; }
    public DateOnly? BirthDate { get; set; }
    public decimal? HeightCm { get; set; }

    /// <summary>1 = sedentario ... 5 = muy activo.</summary>
    public int? ActivityLevel { get; set; }
    public FitnessGoal? Goal { get; set; }

    /// <summary>Hábito que se marca al terminar un entreno: null = el llamado "Gimnasio"; 0 = ninguno.</summary>
    public int? GymHabitId { get; set; }

    /// <summary>Descanso (s) entre series cuando el ejercicio no tiene objetivo, en los básicos; null = 120.</summary>
    public int? RestBasicSeconds { get; set; }

    /// <summary>Lo mismo en el resto de ejercicios; null = 75.</summary>
    public int? RestOtherSeconds { get; set; }
}
