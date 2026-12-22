namespace TaskTracker.Api.Services;

public enum TeamAccessStatus
{
    Owner,
    Member,
    TeamNotFound,
    Forbidden
}

public interface ITeamAccessService
{
    Task<TeamAccessStatus> GetStatusAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);
}
