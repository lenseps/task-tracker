using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Core.Enums;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Services;

public sealed class TeamManagementService(
    ApplicationDbContext dbContext,
    ITeamAccessService teamAccessService,
    UserManager<ApplicationUser> userManager) : ITeamManagementService
{
    public async Task<TeamListResponse> GetTeamsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var teams = await dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Select(member => new
            {
                member.Team.Id,
                member.Team.Name,
                member.Team.Description,
                member.Team.CreatedAt,
                member.Role
            })
            .ToListAsync(cancellationToken);

        return new TeamListResponse(teams.Select(team => new TeamListItemResponse(
            team.Id,
            team.Name,
            team.Description,
            team.Role,
            ToUtcOffset(team.CreatedAt))).ToArray());
    }

    public async Task<TeamManagementResult<TeamResponse>> GetTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await GetMemberAccessStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus != TeamManagementStatus.Success)
        {
            return new TeamManagementResult<TeamResponse>(accessStatus, null);
        }

        var team = await dbContext.Teams
            .AsNoTracking()
            .SingleOrDefaultAsync(team => team.Id == teamId, cancellationToken);
        if (team is null)
        {
            return new TeamManagementResult<TeamResponse>(TeamManagementStatus.TeamNotFound, null);
        }

        return new TeamManagementResult<TeamResponse>(
            TeamManagementStatus.Success,
            new TeamResponse(
                team.Id,
                team.Name,
                team.Description,
                ToUtcOffset(team.CreatedAt)));
    }

    public async Task<TeamManagementResult<TeamMemberListResponse>> GetMembersAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await GetMemberAccessStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus != TeamManagementStatus.Success)
        {
            return new TeamManagementResult<TeamMemberListResponse>(accessStatus, null);
        }

        var members = await (
            from membership in dbContext.TeamMembers.AsNoTracking()
            join user in dbContext.Users.AsNoTracking() on membership.UserId equals user.Id
            where membership.TeamId == teamId
            orderby user.UserName
            select new
            {
                UserId = user.Id,
                user.Email,
                user.UserName,
                membership.Role,
                membership.JoinedAt
            })
            .ToListAsync(cancellationToken);

        return new TeamManagementResult<TeamMemberListResponse>(
            TeamManagementStatus.Success,
            new TeamMemberListResponse(members.Select(member => new TeamMemberResponse(
                member.UserId,
                member.Email,
                member.UserName,
                member.Role,
                ToUtcOffset(member.JoinedAt))).ToArray()));
    }

    public async Task<TeamManagementResult<TeamMemberResponse>> AddMemberAsync(
        Guid teamId,
        Guid actorId,
        string email,
        CancellationToken cancellationToken)
    {
        var accessStatus = await GetOwnerAccessStatusAsync(teamId, actorId, cancellationToken);
        if (accessStatus != TeamManagementStatus.Success)
        {
            return new TeamManagementResult<TeamMemberResponse>(accessStatus, null);
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return new TeamManagementResult<TeamMemberResponse>(TeamManagementStatus.UserNotFound, null);
        }

        if (await dbContext.TeamMembers.AnyAsync(
                member => member.TeamId == teamId && member.UserId == user.Id,
                cancellationToken))
        {
            return new TeamManagementResult<TeamMemberResponse>(TeamManagementStatus.AlreadyMember, null);
        }

        var membership = new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            UserId = user.Id,
            Role = TeamRole.Member,
            JoinedAt = DateTime.UtcNow
        };

        dbContext.TeamMembers.Add(membership);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(membership).State = EntityState.Detached;
            if (await dbContext.TeamMembers.AsNoTracking().AnyAsync(
                    member => member.TeamId == teamId && member.UserId == user.Id,
                    cancellationToken))
            {
                return new TeamManagementResult<TeamMemberResponse>(
                    TeamManagementStatus.AlreadyMember,
                    null);
            }

            throw;
        }

        return new TeamManagementResult<TeamMemberResponse>(
            TeamManagementStatus.Success,
            new TeamMemberResponse(
                user.Id,
                user.Email,
                user.UserName,
                TeamRole.Member,
                ToUtcOffset(membership.JoinedAt)));
    }

    public async Task<TeamManagementStatus> RemoveMemberAsync(
        Guid teamId,
        Guid actorId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var accessStatus = await GetOwnerAccessStatusAsync(teamId, actorId, cancellationToken);
        if (accessStatus != TeamManagementStatus.Success)
        {
            return accessStatus;
        }

        var membership = await dbContext.TeamMembers
            .SingleOrDefaultAsync(
                member => member.TeamId == teamId && member.UserId == userId,
                cancellationToken);
        if (membership is null)
        {
            return TeamManagementStatus.MemberNotFound;
        }

        if (membership.Role == TeamRole.Owner &&
            await dbContext.TeamMembers.CountAsync(
                member => member.TeamId == teamId && member.Role == TeamRole.Owner,
                cancellationToken) <= 1)
        {
            return TeamManagementStatus.LastOwner;
        }

        dbContext.TeamMembers.Remove(membership);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TeamManagementStatus.Success;
    }

    private async Task<TeamManagementStatus> GetMemberAccessStatusAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var status = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        return status switch
        {
            TeamAccessStatus.Owner or TeamAccessStatus.Member => TeamManagementStatus.Success,
            TeamAccessStatus.TeamNotFound => TeamManagementStatus.TeamNotFound,
            _ => TeamManagementStatus.Forbidden
        };
    }

    private async Task<TeamManagementStatus> GetOwnerAccessStatusAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var status = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        return status switch
        {
            TeamAccessStatus.Owner => TeamManagementStatus.Success,
            TeamAccessStatus.TeamNotFound => TeamManagementStatus.TeamNotFound,
            _ => TeamManagementStatus.Forbidden
        };
    }

    private static DateTimeOffset ToUtcOffset(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return new DateTimeOffset(utc);
    }
}
