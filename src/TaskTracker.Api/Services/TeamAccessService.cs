using Microsoft.EntityFrameworkCore;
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
                IsMember = team.Members.Any(member => member.UserId == userId)
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (teamAccess is null)
        {
            return TeamAccessStatus.TeamNotFound;
        }

        return teamAccess.IsMember
            ? TeamAccessStatus.Member
            : TeamAccessStatus.NotMember;
    }
}
