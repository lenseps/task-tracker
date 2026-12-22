namespace TaskTracker.Api.Contracts;

/// <summary>Contains the public information returned for a project.</summary>
public sealed record ProjectResponse(
    Guid Id,
    Guid TeamId,
    string Name,
    string Description,
    DateTimeOffset CreatedAt);
