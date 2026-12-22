using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class CommentService(
    ApplicationDbContext dbContext,
    ITeamAccessService teamAccessService) : ICommentService
{
    public async Task<CommentOperationResult<CommentResponse>> CreateAsync(
        Guid taskId,
        Guid authorId,
        string content,
        CancellationToken cancellationToken)
    {
        var task = await GetTaskTeamAsync(taskId, cancellationToken);
        if (task is null)
        {
            return new CommentOperationResult<CommentResponse>(CommentOperationStatus.TaskNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            task.TeamId,
            authorId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new CommentOperationResult<CommentResponse>(CommentOperationStatus.Forbidden, null);
        }

        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new CommentOperationResult<CommentResponse>(CommentOperationStatus.TaskNotFound, null);
        }

        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            TaskItemId = taskId,
            AuthorId = authorId,
            Content = content,
            CreatedAt = DateTime.UtcNow
        };

        dbContext.Comments.Add(comment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CommentOperationResult<CommentResponse>(
            CommentOperationStatus.Success,
            ToResponse(comment));
    }

    public async Task<CommentOperationResult<CommentListResponse>> GetForTaskAsync(
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var task = await GetTaskTeamAsync(taskId, cancellationToken);
        if (task is null)
        {
            return new CommentOperationResult<CommentListResponse>(CommentOperationStatus.TaskNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            task.TeamId,
            userId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new CommentOperationResult<CommentListResponse>(CommentOperationStatus.Forbidden, null);
        }

        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new CommentOperationResult<CommentListResponse>(CommentOperationStatus.TaskNotFound, null);
        }

        var comments = await dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.TaskItemId == taskId)
            .OrderBy(comment => comment.CreatedAt)
            .ThenBy(comment => comment.Id)
            .ToListAsync(cancellationToken);

        return new CommentOperationResult<CommentListResponse>(
            CommentOperationStatus.Success,
            new CommentListResponse(comments.Select(ToResponse).ToArray()));
    }

    private Task<TaskTeam?> GetTaskTeamAsync(Guid taskId, CancellationToken cancellationToken)
    {
        return dbContext.TaskItems
            .AsNoTracking()
            .Where(task => task.Id == taskId)
            .Select(task => new TaskTeam(task.Project.TeamId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static CommentResponse ToResponse(Comment comment)
    {
        var createdAtUtc = comment.CreatedAt.Kind == DateTimeKind.Local
            ? comment.CreatedAt.ToUniversalTime()
            : DateTime.SpecifyKind(comment.CreatedAt, DateTimeKind.Utc);

        return new CommentResponse(
            comment.Id,
            comment.TaskItemId,
            comment.AuthorId,
            comment.Content,
            new DateTimeOffset(createdAtUtc));
    }

    private sealed record TaskTeam(Guid TeamId);
}
