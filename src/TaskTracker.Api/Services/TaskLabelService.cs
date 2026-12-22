using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class TaskLabelService(
    ApplicationDbContext dbContext,
    ITeamAccessService teamAccessService) : ITaskLabelService
{
    public async Task<TaskLabelOperationResult<LabelResponse>> AssignAsync(
        Guid taskId,
        Guid labelId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var (accessStatus, teamId) = await GetTaskTeamAccessAsync(taskId, userId, cancellationToken);
        if (accessStatus != TaskLabelOperationStatus.Success)
        {
            return new TaskLabelOperationResult<LabelResponse>(accessStatus, null);
        }

        var label = await dbContext.Labels
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == labelId, cancellationToken);
        if (label is null || label.TeamId != teamId)
        {
            return new TaskLabelOperationResult<LabelResponse>(
                TaskLabelOperationStatus.LabelNotFound,
                null);
        }

        var alreadyAssigned = await dbContext.TaskLabels.AnyAsync(
            association => association.TaskItemId == taskId && association.LabelId == labelId,
            cancellationToken);
        if (alreadyAssigned)
        {
            return new TaskLabelOperationResult<LabelResponse>(
                TaskLabelOperationStatus.AlreadyAssigned,
                null);
        }

        var association = new TaskLabel { TaskItemId = taskId, LabelId = labelId };
        dbContext.TaskLabels.Add(association);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 })
        {
            dbContext.Entry(association).State = EntityState.Detached;
            return new TaskLabelOperationResult<LabelResponse>(
                TaskLabelOperationStatus.AlreadyAssigned,
                null);
        }

        return new TaskLabelOperationResult<LabelResponse>(
            TaskLabelOperationStatus.Success,
            ToResponse(label));
    }

    public async Task<TaskLabelOperationStatus> RemoveAsync(
        Guid taskId,
        Guid labelId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var (accessStatus, teamId) = await GetTaskTeamAccessAsync(taskId, userId, cancellationToken);
        if (accessStatus != TaskLabelOperationStatus.Success)
        {
            return accessStatus;
        }

        var labelBelongsToTeam = await dbContext.Labels.AnyAsync(
            label => label.Id == labelId && label.TeamId == teamId,
            cancellationToken);
        if (!labelBelongsToTeam)
        {
            return TaskLabelOperationStatus.LabelNotFound;
        }

        var association = await dbContext.TaskLabels
            .SingleOrDefaultAsync(
                item => item.TaskItemId == taskId && item.LabelId == labelId,
                cancellationToken);
        if (association is null)
        {
            return TaskLabelOperationStatus.AssociationNotFound;
        }

        dbContext.TaskLabels.Remove(association);
        await dbContext.SaveChangesAsync(cancellationToken);
        return TaskLabelOperationStatus.Success;
    }

    public async Task<TaskLabelOperationResult<LabelListResponse>> GetForTaskAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var (accessStatus, teamId) = await GetTaskTeamAccessAsync(taskId, userId, cancellationToken);
        if (accessStatus != TaskLabelOperationStatus.Success)
        {
            return new TaskLabelOperationResult<LabelListResponse>(accessStatus, null);
        }

        var labels = await dbContext.TaskLabels
            .AsNoTracking()
            .Where(association =>
                association.TaskItemId == taskId &&
                association.Label.TeamId == teamId)
            .OrderBy(association => association.Label.Name)
            .ThenBy(association => association.LabelId)
            .Select(association => new LabelResponse(
                association.Label.Id,
                association.Label.TeamId,
                association.Label.Name,
                association.Label.Color))
            .ToArrayAsync(cancellationToken);

        return new TaskLabelOperationResult<LabelListResponse>(
            TaskLabelOperationStatus.Success,
            new LabelListResponse(labels));
    }

    private async Task<(TaskLabelOperationStatus Status, Guid? TeamId)> GetTaskTeamAccessAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var teamId = await dbContext.TaskItems
            .AsNoTracking()
            .Where(task => task.Id == taskId)
            .Select(task => (Guid?)task.Project.TeamId)
            .SingleOrDefaultAsync(cancellationToken);
        if (teamId is null)
        {
            return (TaskLabelOperationStatus.TaskNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            teamId.Value,
            userId,
            cancellationToken);
        return accessStatus switch
        {
            TeamAccessStatus.Owner or TeamAccessStatus.Member =>
                (TaskLabelOperationStatus.Success, teamId),
            TeamAccessStatus.TeamNotFound =>
                (TaskLabelOperationStatus.TaskNotFound, null),
            _ => (TaskLabelOperationStatus.Forbidden, null)
        };
    }

    private static LabelResponse ToResponse(Label label)
    {
        return new LabelResponse(label.Id, label.TeamId, label.Name, label.Color);
    }
}
