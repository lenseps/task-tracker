using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum CommentOperationStatus
{
    Success,
    TaskNotFound,
    Forbidden
}

public sealed record CommentOperationResult<T>(CommentOperationStatus Status, T? Value);

public interface ICommentService
{
    Task<CommentOperationResult<CommentResponse>> CreateAsync(
        Guid taskId,
        Guid authorId,
        string content,
        CancellationToken cancellationToken);

    Task<CommentOperationResult<CommentListResponse>> GetForTaskAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken);
}
