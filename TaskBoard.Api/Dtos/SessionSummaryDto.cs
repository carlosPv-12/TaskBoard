namespace TaskBoard.Api.Dtos;

public class SessionSummaryDto
{
    public int SessionId { get; set; }
    public DateOnly Date { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? DurationMinutes { get; set; }
    public int? SessionRpe { get; set; }
    public string? Notes { get; set; }
    public int SetsDone { get; set; }

    /// <summary>Series que pedían las rutinas; null si ningún ejercicio tenía objetivo.</summary>
    public int? SetsTarget { get; set; }
    public decimal VolumeKg { get; set; }

    /// <summary>Ejercicios terminados, a medias (con series sin terminar), saltados y sin tocar.</summary>
    public ExerciseCountsDto Exercises { get; set; } = new();
    public int TotalReps { get; set; }
    public decimal? BodyWeightKg { get; set; }
    public List<SummaryRecordDto> Records { get; set; } = new();
    public List<SummaryComparisonDto> Comparison { get; set; } = new();
    public string? ComparedWith { get; set; }
    public List<MuscleSetsDto> Muscles { get; set; } = new();
}

/// <summary>Kind: E1rm · MaxLoad · RepsAtLoad · MaxReps.</summary>
public class SummaryRecordDto
{
    public int ExerciseId { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public decimal Previous { get; set; }

    /// <summary>Carga a la que se hicieron las repeticiones (solo RepsAtLoad).</summary>
    public decimal? AtLoadKg { get; set; }
}

public class SummaryComparisonDto
{
    public int ExerciseId { get; set; }
    public string ExerciseName { get; set; } = string.Empty;

    /// <summary>"kg" (volumen efectivo) o "reps" cuando no hay carga medible.</summary>
    public string Unit { get; set; } = "kg";
    public decimal Current { get; set; }
    public decimal Previous { get; set; }

    /// <summary>up · down · same</summary>
    public string Direction { get; set; } = "same";
}

public class MuscleSetsDto
{
    public string Muscle { get; set; } = string.Empty;
    public decimal Sets { get; set; }
}

public class ExerciseCountsDto
{
    public int Done { get; set; }
    public int Partial { get; set; }
    public int Skipped { get; set; }
    public int Untouched { get; set; }
    public List<string> PartialNames { get; set; } = new();
    public List<string> SkippedNames { get; set; } = new();
}
