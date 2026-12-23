namespace TaskTracker.Api.Contracts;

/// <summary>Contains the tasks visible in a project.</summary>
public sealed record TaskListResponse(IReadOnlyList<TaskResponse> Tasks);
