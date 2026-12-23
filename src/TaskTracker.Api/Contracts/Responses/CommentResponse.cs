namespace TaskTracker.Api.Contracts;

/// <summary>Contains the public information returned for a comment.</summary>
public sealed record CommentResponse(
    Guid Id,
    Guid TaskItemId,
    Guid AuthorId,
    string Content,
    DateTimeOffset CreatedAt);
