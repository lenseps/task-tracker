using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum TaskLabelOperationStatus
{
    Success,
    TaskNotFound,
    LabelNotFound,
    AssociationNotFound,
    Forbidden,
    AlreadyAssigned
}

public sealed record TaskLabelOperationResult<T>(TaskLabelOperationStatus Status, T? Value);

public interface ITaskLabelService
{
    Task<TaskLabelOperationResult<LabelResponse>> AssignAsync(
        Guid taskId,
        Guid labelId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<TaskLabelOperationStatus> RemoveAsync(
        Guid taskId,
        Guid labelId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<TaskLabelOperationResult<LabelListResponse>> GetForTaskAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken);
}
