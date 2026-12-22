namespace TaskTracker.Api.Contracts;

/// <summary>Contains the public information returned for a label.</summary>
public sealed record LabelResponse(Guid Id, Guid TeamId, string Name, string Color);
