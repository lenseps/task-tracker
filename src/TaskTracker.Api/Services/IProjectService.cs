using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public sealed record ProjectOperationResult<T>(TeamAccessStatus Status, T? Value);

public interface IProjectService
{
    Task<ProjectOperationResult<ProjectResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string description,
        CancellationToken cancellationToken);

    Task<ProjectOperationResult<ProjectListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);
}
