using TaskTracker.Api.Contracts;

namespace TaskTracker.Api.Services;

public enum TeamManagementStatus
{
    Success,
    TeamNotFound,
    Forbidden,
    UserNotFound,
    AlreadyMember,
    MemberNotFound,
    LastOwner
}

public sealed record TeamManagementResult<T>(TeamManagementStatus Status, T? Value);

public interface ITeamManagementService
{
    Task<TeamListResponse> GetTeamsAsync(Guid userId, CancellationToken cancellationToken);

    Task<TeamManagementResult<TeamResponse>> GetTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<TeamManagementResult<TeamMemberListResponse>> GetMembersAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<TeamManagementResult<TeamMemberResponse>> AddMemberAsync(
        Guid teamId,
        Guid actorId,
        string email,
        CancellationToken cancellationToken);

    Task<TeamManagementStatus> RemoveMemberAsync(
        Guid teamId,
        Guid actorId,
        Guid userId,
        CancellationToken cancellationToken);
}
