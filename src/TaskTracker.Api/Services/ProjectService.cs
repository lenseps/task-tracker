using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class ProjectService(
    ApplicationDbContext dbContext,
    ITeamAccessService teamAccessService) : IProjectService
{
    public async Task<ProjectOperationResult<ProjectResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string description,
        CancellationToken cancellationToken)
    {
        var accessStatus = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus != TeamAccessStatus.Owner)
        {
            var failureStatus = accessStatus == TeamAccessStatus.TeamNotFound
                ? TeamAccessStatus.TeamNotFound
                : TeamAccessStatus.Forbidden;
            return new ProjectOperationResult<ProjectResponse>(failureStatus, null);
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
            TeamAccessStatus.Owner,
            ToResponse(project));
    }

    public async Task<ProjectOperationResult<ProjectListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus is TeamAccessStatus.TeamNotFound or TeamAccessStatus.Forbidden)
        {
            return new ProjectOperationResult<ProjectListResponse>(accessStatus, null);
        }

        var projects = await dbContext.Projects
            .AsNoTracking()
            .Where(project => project.TeamId == teamId)
            .ToListAsync(cancellationToken);

        return new ProjectOperationResult<ProjectListResponse>(
            accessStatus,
            new ProjectListResponse(projects.Select(ToResponse).ToArray()));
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
