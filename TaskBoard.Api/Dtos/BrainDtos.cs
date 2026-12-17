namespace TaskBoard.Api.Dtos;

public record BrainNoteRefDto(string Path, string Title, string Folder);

public record BrainSearchResultDto(string Path, string Title, string Folder, string Snippet);

public record BrainMilestoneDto(string Text, DateOnly Date, int DaysLeft);

public record BrainStatusDto(
    string? Now, List<string> Questions, string? LastLog, List<BrainMilestoneDto> Milestones, int PendingCaptures,
    List<BrainNoteRefDto> Links);

/// <summary>Connected = false: no hay token, o esta cuenta no es la dueña.</summary>
public record BrainOverviewDto(bool Connected, DateTime? SyncedAt, bool SyncFailing, BrainStatusDto? Status);

public record BrainNoteDto(string Path, string Title, string Content, DateTime UpdatedAt, List<BrainNoteRefDto> Links);

public record SaveCaptureDto(string? Text, string? Type, string? Link, string? ClientId);

public record BrainCaptureDto(int Id, string Type, string Text, string? Link, DateTime CreatedAt, bool Pending);

public record BrainWidgetDto(bool Connected, List<string> Questions, int PendingCaptures);
