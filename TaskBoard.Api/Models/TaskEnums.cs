namespace TaskBoard.Api.Models;

public enum TaskKind { Simple, Course, Project, Goal }

public enum TaskState { Pending, InProgress, Paused, Done }

public enum ProgressMode { Manual, Subtasks, Time }

/// <summary>Quién creó algo: la app o Claude por el conector.</summary>
public enum ItemSource { App, Claude }
