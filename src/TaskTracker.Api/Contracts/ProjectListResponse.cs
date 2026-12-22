namespace TaskTracker.Api.Contracts;

/// <summary>Contains the projects visible in a team.</summary>
public sealed record ProjectListResponse(IReadOnlyList<ProjectResponse> Projects);
