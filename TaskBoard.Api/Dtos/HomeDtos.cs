using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public record DashboardLayoutDto(int Version, List<DashboardWidgetDto> Widgets);

public record DashboardWidgetDto(string Id, string Type, string Size, WidgetSettingsDto? Settings = null);

/// <summary>Los ajustes que existen; cualquier otro se descarta.</summary>
public record WidgetSettingsDto(int? AreaId = null);

public record AreaTagDto(int Id, string Name, string Color);

public record TodayWidgetDto(DayDto Day, List<AreaTagDto> Areas);

public record TimerWidgetDto(ActiveTimerDto? Active, BlockDto? Next);

public record RoutineTagDto(int Id, string Name, string? Color);

public record ImprovedExerciseDto(int ExerciseId, string Name, decimal Percent);

public record GymWidgetDto(
    RoutineTagDto? Routine,
    int? ActiveSessionId,
    int StreakWeeks,
    int WeekSessions,
    int WeeklyTarget,
    List<RecentRecordDto> Records,
    List<ImprovedExerciseDto> Improved,
    string StreakUnit = "weeks");

public record HabitTodayDto(int Id, string Name, bool Done, int WeekCount, int Target, int Streak, string StreakUnit);

public record PlanAreaDto(string Name, string Color, int Minutes, int GoalMinutes);

public record ExamDto(int TaskId, string Title, DateOnly DueDate, int DaysLeft);

/// <summary>Una semana de descarga: la de ahora (Active) o la que empieza en DaysUntil días.</summary>
public record DeloadWeekDto(DateOnly Start, DateOnly End, bool Active, int DaysUntil);

public record PlanWidgetDto(
    int Percent,
    double Hours,
    int HoursGoal,
    int MilestonesDone,
    int MilestonesTotal,
    List<PlanAreaDto> Areas,
    List<ExamDto> Exams,
    string? DayNote,
    DeloadWeekDto? Deload = null);

public record BodyWidgetDto(decimal? WeightKg, DateOnly? Date, decimal? Change30, List<WeightPointDto> Points);
