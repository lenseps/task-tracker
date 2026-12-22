using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class ProjectService(ApplicationDbContext dbContext) : IProjectService
{
    public async Task<ProjectOperationResult<ProjectResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string description,
        CancellationToken cancellationToken)
    {
        var accessStatus = await GetAccessStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus != ProjectOperationStatus.Success)
        {
            return new ProjectOperationResult<ProjectResponse>(accessStatus, null);
        }

        var createdAt = DateTime.UtcNow;
        var project = new Project
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Name = name,
            Description = description,
            CreatedAt = createdAt
        };

        dbContext.Projects.Add(project);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ProjectOperationResult<ProjectResponse>(
            ProjectOperationStatus.Success,
            ToResponse(project));
    }

    public async Task<ProjectOperationResult<ProjectListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await GetAccessStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus != ProjectOperationStatus.Success)
        {
            return new ProjectOperationResult<ProjectListResponse>(accessStatus, null);
        }

        var projects = await dbContext.Projects
            .AsNoTracking()
            .Where(project => project.TeamId == teamId)
            .ToListAsync(cancellationToken);

        return new ProjectOperationResult<ProjectListResponse>(
            ProjectOperationStatus.Success,
            new ProjectListResponse(projects.Select(ToResponse).ToArray()));
    }

    private async Task<ProjectOperationStatus> GetAccessStatusAsync(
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
            return ProjectOperationStatus.TeamNotFound;
        }

        return teamAccess.IsMember
            ? ProjectOperationStatus.Success
            : ProjectOperationStatus.Forbidden;
    }

    private static ProjectResponse ToResponse(Project project)
    {
        var createdAtUtc = DateTime.SpecifyKind(project.CreatedAt, DateTimeKind.Utc);
        return new ProjectResponse(
            project.Id,
            project.TeamId,
            project.Name,
            project.Description,
            new DateTimeOffset(createdAtUtc));
    }
}
