using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public interface ITeamCreationService
{
    Task<TeamResponse> CreateAsync(
        string name,
        string description,
        Guid creatorId,
        CancellationToken cancellationToken);
}
