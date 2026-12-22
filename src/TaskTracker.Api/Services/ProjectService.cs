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
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new ProjectOperationResult<ProjectResponse>(ProjectOperationStatus.TeamNotFound, null);
        }

        if (accessStatus != TeamAccessStatus.Owner)
        {
            return new ProjectOperationResult<ProjectResponse>(ProjectOperationStatus.Forbidden, null);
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

    public async Task<ProjectOperationResult<ProjectResponse>> UpdateAsync(
        Guid projectId,
        Guid userId,
        string name,
        string description,
        CancellationToken cancellationToken)
    {
        var project = await dbContext.Projects
            .SingleOrDefaultAsync(item => item.Id == projectId, cancellationToken);
        if (project is null)
        {
            return new ProjectOperationResult<ProjectResponse>(ProjectOperationStatus.ProjectNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            project.TeamId,
            userId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new ProjectOperationResult<ProjectResponse>(ProjectOperationStatus.TeamNotFound, null);
        }

        if (accessStatus != TeamAccessStatus.Owner)
        {
            return new ProjectOperationResult<ProjectResponse>(ProjectOperationStatus.Forbidden, null);
        }

        project.Name = name;
        project.Description = description;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ProjectOperationResult<ProjectResponse>(
            ProjectOperationStatus.Success,
            ToResponse(project));
    }

    public async Task<ProjectOperationStatus> DeleteAsync(
        Guid projectId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var project = await dbContext.Projects
            .SingleOrDefaultAsync(item => item.Id == projectId, cancellationToken);
        if (project is null)
        {
            return ProjectOperationStatus.ProjectNotFound;
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            project.TeamId,
            userId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return ProjectOperationStatus.TeamNotFound;
        }

        if (accessStatus != TeamAccessStatus.Owner)
        {
            return ProjectOperationStatus.Forbidden;
        }

        dbContext.Projects.Remove(project);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ProjectOperationStatus.Success;
    }

    public async Task<ProjectOperationResult<ProjectListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new ProjectOperationResult<ProjectListResponse>(ProjectOperationStatus.TeamNotFound, null);
        }

        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new ProjectOperationResult<ProjectListResponse>(ProjectOperationStatus.Forbidden, null);
        }

        var projects = await dbContext.Projects
            .AsNoTracking()
            .Where(project => project.TeamId == teamId)
            .ToListAsync(cancellationToken);

        return new ProjectOperationResult<ProjectListResponse>(
            ProjectOperationStatus.Success,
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
