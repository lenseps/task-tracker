using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum LabelOperationStatus
{
    Success,
    TeamNotFound,
    LabelNotFound,
    Forbidden
}

public sealed record LabelOperationResult<T>(LabelOperationStatus Status, T? Value);

public interface ILabelService
{
    Task<LabelOperationResult<LabelResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string color,
        CancellationToken cancellationToken);

    Task<LabelOperationResult<LabelResponse>> UpdateAsync(
        Guid labelId,
        Guid userId,
        string name,
        string color,
        CancellationToken cancellationToken);

    Task<LabelOperationResult<LabelListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);
}
