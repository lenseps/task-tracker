namespace TaskTracker.Api.Contracts;

/// <summary>Contains the public information returned for a team.</summary>
public sealed record TeamResponse(Guid Id, string Name, string Description, DateTimeOffset CreatedAt);
