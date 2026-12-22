namespace TaskTracker.Api.Services;

public enum TeamAccessStatus
{
    Member,
    TeamNotFound,
    NotMember
}

public interface ITeamAccessService
{
    Task<TeamAccessStatus> GetStatusAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);
}
