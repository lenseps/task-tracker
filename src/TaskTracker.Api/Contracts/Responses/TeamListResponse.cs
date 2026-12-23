namespace TaskTracker.Api.Contracts;

/// <summary>Contains the teams available to the current user.</summary>
public sealed record TeamListResponse(IReadOnlyList<TeamListItemResponse> Teams);
