using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;
using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum TaskOperationStatus
{
    Success,
    ProjectNotFound,
    Forbidden,
    InvalidAssignee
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

    Task<TaskOperationResult<TaskListResponse>> GetForProjectAsync(
        Guid projectId,
        Guid userId,
        CancellationToken cancellationToken);
}
