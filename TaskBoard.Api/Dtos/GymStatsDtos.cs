using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

// ── Resumen ─────────────────────────────────────────────
public class OverviewStatsDto
{
    public int WeeklyTarget { get; set; }
    public List<WeekStatDto> Weeks { get; set; } = new();

    /// <summary>Semanas seguidas llegando al objetivo, contando hacia atrás (la actual solo si ya llega).</summary>
    public int StreakWeeks { get; set; }

    /// <summary>«weeks» o «days» (un hábito diario cuenta días). StreakWeeks guarda el número en esa unidad.</summary>
    public string StreakUnit { get; set; } = "weeks";
    public double? AverageDurationMinutes { get; set; }

    /// <summary>Un día por entrada, solo los que tienen entreno (últimos 365 días).</summary>
    public List<HeatDayDto> Heatmap { get; set; } = new();
    public List<RecentRecordDto> RecentRecords { get; set; } = new();
}

public class WeekStatDto
{
    public DateOnly WeekStart { get; set; }
    public int Sessions { get; set; }
    public decimal VolumeKg { get; set; }
}

public class HeatDayDto
{
    public DateOnly Date { get; set; }
    public int Sessions { get; set; }
}

public class RecentRecordDto
{
    public int ExerciseId { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public decimal OneRepMaxKg { get; set; }
    public decimal PreviousKg { get; set; }
    public DateOnly Date { get; set; }
}

// ── Ejercicio ───────────────────────────────────────────
public class ExerciseStatsDto
{
    public int ExerciseId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ExerciseType Type { get; set; }
    public LoadMode LoadMode { get; set; }

    /// <summary>Peso corporal sin ninguna medición: la carga no se puede calcular.</summary>
    public bool NeedsBodyWeight { get; set; }

    /// <summary>Sin carga medible: se muestran repeticiones en vez de kilos.</summary>
    public bool RepsMode { get; set; }
    public List<ExercisePointDto> Points { get; set; } = new();
    public List<RepRecordDto> Records { get; set; } = new();
    public List<ExerciseSessionDto> History { get; set; } = new();
    public decimal? SuggestedWeight { get; set; }
    public int? SuggestedReps { get; set; }
    public string? SuggestionReason { get; set; }
}

public class ExercisePointDto
{
    public DateOnly Date { get; set; }
    public decimal? OneRepMaxKg { get; set; }
    public decimal? BestLoadKg { get; set; }
    public int TotalReps { get; set; }
    public int MaxReps { get; set; }
    public decimal VolumeKg { get; set; }
}

/// <summary>La carga más alta con la que has hecho al menos N repeticiones.</summary>
public class RepRecordDto
{
    public int Reps { get; set; }
    public decimal LoadKg { get; set; }
    public DateOnly Date { get; set; }
}

public class ExerciseSessionDto
{
    public int SessionId { get; set; }
    public DateOnly Date { get; set; }
    public List<ExerciseSetDto> Sets { get; set; } = new();
}

public class ExerciseSetDto
{
    public decimal? Weight { get; set; }
    public decimal? LoadKg { get; set; }
    public int? Reps { get; set; }
}

// ── Músculos ────────────────────────────────────────────
public class MuscleStatsDto
{
    public int BandMin { get; set; }
    public int BandMax { get; set; }
    public List<DateOnly> Weeks { get; set; } = new();
    public List<MuscleWeeklyDto> Muscles { get; set; } = new();
    public List<SplitShareDto> Split { get; set; } = new();
}

public class MuscleWeeklyDto
{
    public string Muscle { get; set; } = string.Empty;

    /// <summary>Series por semana, en el mismo orden que Weeks.</summary>
    public List<decimal> Sets { get; set; } = new();

    /// <summary>Semana en curso (a medias).</summary>
    public decimal ThisWeekSets { get; set; }

    /// <summary>Última semana completa.</summary>
    public decimal LastWeekSets { get; set; }

    /// <summary>low · ok · high, según la última semana completa.</summary>
    public string Status { get; set; } = "ok";
}

public class SplitShareDto
{
    /// <summary>Empuje · Tirón · Pierna · Otros</summary>
    public string Name { get; set; } = string.Empty;
    public decimal Sets { get; set; }
    public decimal Percent { get; set; }
}

// ── Cuerpo ──────────────────────────────────────────────
public class BodyStatsDto
{
    public BodySummaryDto Summary { get; set; } = new();
    public List<RelativeStrengthDto> Lifts { get; set; } = new();
}

public class RelativeStrengthDto
{
    public string Lift { get; set; } = string.Empty;
    public int? ExerciseId { get; set; }
    public string? ExerciseName { get; set; }
    public decimal? OneRepMaxKg { get; set; }
    public decimal? BodyWeightKg { get; set; }

    /// <summary>1RM estimado ÷ peso corporal.</summary>
    public decimal? Ratio { get; set; }
    public string? Level { get; set; }

    /// <summary>Qué ratio da el siguiente nivel.</summary>
    public decimal? NextLevelRatio { get; set; }
    public string? NextLevel { get; set; }
}
