namespace TaskTracker.Api.Contracts;

/// <summary>Contains the members of a team.</summary>
public sealed record TeamMemberListResponse(IReadOnlyList<TeamMemberResponse> Members);
