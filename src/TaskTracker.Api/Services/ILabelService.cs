using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public sealed record LabelOperationResult<T>(TeamAccessStatus Status, T? Value);

public interface ILabelService
{
    Task<LabelOperationResult<LabelResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string color,
        CancellationToken cancellationToken);

    Task<LabelOperationResult<LabelListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);
}
