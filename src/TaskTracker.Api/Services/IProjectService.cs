using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum ProjectOperationStatus
{
    Success,
    TeamNotFound,
    ProjectNotFound,
    Forbidden
}

public sealed record ProjectOperationResult<T>(ProjectOperationStatus Status, T? Value);

public interface IProjectService
{
    Task<ProjectOperationResult<ProjectResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string description,
        CancellationToken cancellationToken);

    Task<ProjectOperationResult<ProjectResponse>> UpdateAsync(
        Guid projectId,
        Guid userId,
        string name,
        string description,
        CancellationToken cancellationToken);

    Task<ProjectOperationStatus> DeleteAsync(
        Guid projectId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<ProjectOperationResult<ProjectListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);
}
