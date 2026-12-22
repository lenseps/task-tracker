namespace TaskTracker.Api.Contracts;

/// <summary>Contains the labels visible in a team.</summary>
public sealed record LabelListResponse(IReadOnlyList<LabelResponse> Labels);
