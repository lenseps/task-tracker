namespace TaskTracker.Api.Contracts;

/// <summary>Contains the comments visible on a task.</summary>
public sealed record CommentListResponse(IReadOnlyList<CommentResponse> Comments);
