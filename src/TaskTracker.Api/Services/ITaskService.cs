using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;
using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum TaskOperationStatus
{
    Success,
    ProjectNotFound,
    TaskNotFound,
    Forbidden,
    InvalidAssignee,
    LabelNotFound,
    InvalidStatus,
    InvalidDateRange
}

public sealed record TaskOperationResult<T>(TaskOperationStatus Status, T? Value);

public interface ITaskService
{
    Task<TaskOperationResult<TaskResponse>> CreateAsync(
        Guid projectId,
        Guid creatorId,
        string title,
        string description,
        Guid? assigneeId,
        TaskItemStatus status,
        DateTimeOffset? dueDate,
        CancellationToken cancellationToken);

    Task<TaskOperationResult<TaskResponse>> UpdateAsync(
        Guid taskId,
        Guid userId,
        string title,
        string description,
        TaskItemStatus status,
        Guid? assigneeId,
        DateTimeOffset? dueDate,
        CancellationToken cancellationToken);

    Task<TaskOperationStatus> DeleteAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<TaskOperationResult<TaskListResponse>> GetForProjectAsync(
        Guid projectId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<TaskOperationResult<TaskListResponse>> SearchAsync(
        Guid userId,
        TaskSearchRequest request,
        CancellationToken cancellationToken);
}
