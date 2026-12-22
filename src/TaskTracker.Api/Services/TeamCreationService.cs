using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Core.Enums;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class TeamCreationService(ApplicationDbContext dbContext) : ITeamCreationService
{
    public async Task<TeamResponse> CreateAsync(
        string name,
        string description,
        Guid creatorId,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTime.UtcNow;
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            CreatedAt = createdAt
        };
        var ownerMembership = new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = creatorId,
            Role = TeamRole.Owner,
            JoinedAt = createdAt
        };

        dbContext.AddRange(team, ownerMembership);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new TeamResponse(
            team.Id,
            team.Name,
            team.Description,
            new DateTimeOffset(createdAt));
    }
}
