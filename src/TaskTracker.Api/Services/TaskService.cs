using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;
using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;

namespace TaskTracker.Api.Services;

public sealed class TaskService(
    ApplicationDbContext dbContext,
    ITeamAccessService teamAccessService) : ITaskService
{
    public async Task<TaskOperationResult<TaskResponse>> CreateAsync(
        Guid projectId,
        Guid creatorId,
        string title,
        string description,
        Guid? assigneeId,
        TaskItemStatus status,
        DateTimeOffset? dueDate,
        CancellationToken cancellationToken)
    {
        var project = await dbContext.Projects
            .AsNoTracking()
            .Where(item => item.Id == projectId)
            .Select(item => new { item.TeamId })
            .SingleOrDefaultAsync(cancellationToken);

        if (project is null)
        {
            return new TaskOperationResult<TaskResponse>(TaskOperationStatus.ProjectNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            project.TeamId,
            creatorId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new TaskOperationResult<TaskResponse>(TaskOperationStatus.Forbidden, null);
        }

        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new TaskOperationResult<TaskResponse>(TaskOperationStatus.ProjectNotFound, null);
        }

        if (assigneeId is Guid candidateId &&
            !await dbContext.TeamMembers.AnyAsync(
                member => member.TeamId == project.TeamId && member.UserId == candidateId,
                cancellationToken))
        {
            return new TaskOperationResult<TaskResponse>(TaskOperationStatus.InvalidAssignee, null);
        }

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Title = title,
            Description = description,
            AssigneeId = assigneeId,
            CreatedById = creatorId,
            Status = status,
            DueDate = dueDate?.UtcDateTime
        };

        dbContext.TaskItems.Add(task);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new TaskOperationResult<TaskResponse>(TaskOperationStatus.Success, ToResponse(task));
    }

    public async Task<TaskOperationResult<TaskResponse>> UpdateAsync(
        Guid taskId,
        Guid userId,
        string title,
        string description,
        TaskItemStatus status,
        Guid? assigneeId,
        DateTimeOffset? dueDate,
        CancellationToken cancellationToken)
    {
        var taskResult = await GetTaskForMemberAsync(taskId, userId, cancellationToken);
        if (taskResult.Status != TaskOperationStatus.Success)
        {
            return new TaskOperationResult<TaskResponse>(taskResult.Status, null);
        }

        var task = taskResult.Value
            ?? throw new InvalidOperationException("Task lookup succeeded without a task.");

        if (assigneeId is Guid candidateId &&
            !await dbContext.TeamMembers.AnyAsync(
                member => member.TeamId == task.Project.TeamId && member.UserId == candidateId,
                cancellationToken))
        {
            return new TaskOperationResult<TaskResponse>(TaskOperationStatus.InvalidAssignee, null);
        }

        task.Title = title;
        task.Description = description;
        task.Status = status;
        task.AssigneeId = assigneeId;
        task.DueDate = dueDate?.UtcDateTime;

        await dbContext.SaveChangesAsync(cancellationToken);
        return new TaskOperationResult<TaskResponse>(TaskOperationStatus.Success, ToResponse(task));
    }

    public async Task<TaskOperationStatus> DeleteAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var taskResult = await GetTaskForMemberAsync(taskId, userId, cancellationToken);
        if (taskResult.Status != TaskOperationStatus.Success)
        {
            return taskResult.Status;
        }

        var task = taskResult.Value
            ?? throw new InvalidOperationException("Task lookup succeeded without a task.");
        dbContext.TaskItems.Remove(task);
        await dbContext.SaveChangesAsync(cancellationToken);
        return TaskOperationStatus.Success;
    }

    public async Task<TaskOperationResult<TaskListResponse>> GetForProjectAsync(
        Guid projectId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var project = await dbContext.Projects
            .AsNoTracking()
            .Where(item => item.Id == projectId)
            .Select(item => new { item.TeamId })
            .SingleOrDefaultAsync(cancellationToken);

        if (project is null)
        {
            return new TaskOperationResult<TaskListResponse>(TaskOperationStatus.ProjectNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            project.TeamId,
            userId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new TaskOperationResult<TaskListResponse>(TaskOperationStatus.Forbidden, null);
        }

        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new TaskOperationResult<TaskListResponse>(TaskOperationStatus.ProjectNotFound, null);
        }

        var tasks = await dbContext.TaskItems
            .AsNoTracking()
            .Where(task => task.ProjectId == projectId)
            .ToListAsync(cancellationToken);

        return new TaskOperationResult<TaskListResponse>(
            TaskOperationStatus.Success,
            new TaskListResponse(tasks.Select(ToResponse).ToArray()));
    }

    private async Task<TaskOperationResult<TaskItem>> GetTaskForMemberAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var task = await dbContext.TaskItems
            .Include(item => item.Project)
            .SingleOrDefaultAsync(item => item.Id == taskId, cancellationToken);
        if (task is null)
        {
            return new TaskOperationResult<TaskItem>(TaskOperationStatus.TaskNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            task.Project.TeamId,
            userId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new TaskOperationResult<TaskItem>(TaskOperationStatus.Forbidden, null);
        }

        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new TaskOperationResult<TaskItem>(TaskOperationStatus.TaskNotFound, null);
        }

        return new TaskOperationResult<TaskItem>(TaskOperationStatus.Success, task);
    }

    private static TaskResponse ToResponse(TaskItem task)
    {
        return new TaskResponse(
            task.Id,
            task.ProjectId,
            task.Title,
            task.Description,
            task.AssigneeId,
            task.CreatedById,
            task.Status,
            new DateTimeOffset(task.CreatedAt),
            new DateTimeOffset(task.UpdatedAt),
            ToUtcOffset(task.DueDate));
    }

    private static DateTimeOffset? ToUtcOffset(DateTime? value)
    {
        if (value is null)
        {
            return null;
        }

        var utc = value.Value.Kind == DateTimeKind.Local
            ? value.Value.ToUniversalTime()
            : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
        return new DateTimeOffset(utc);
    }
}
