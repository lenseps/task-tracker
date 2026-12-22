using Microsoft.EntityFrameworkCore;
using TaskTracker.Core.Enums;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class TeamAccessService(ApplicationDbContext dbContext) : ITeamAccessService
{
    public async Task<TeamAccessStatus> GetStatusAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var teamAccess = await dbContext.Teams
            .Where(team => team.Id == teamId)
            .Select(team => new
            {
                HasMembership = team.Members.Any(member => member.UserId == userId),
                IsOwner = team.Members.Any(member =>
                    member.UserId == userId && member.Role == TeamRole.Owner),
                IsMember = team.Members.Any(member =>
                    member.UserId == userId && member.Role == TeamRole.Member)
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (teamAccess is null)
        {
            return TeamAccessStatus.TeamNotFound;
        }

        if (!teamAccess.HasMembership)
        {
            return TeamAccessStatus.Forbidden;
        }

        if (teamAccess.IsOwner)
        {
            return TeamAccessStatus.Owner;
        }

        return teamAccess.IsMember
            ? TeamAccessStatus.Member
            : TeamAccessStatus.Forbidden;
    }
}
