using Microsoft.EntityFrameworkCore;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;

namespace TaskTracker.Api.Services;

public sealed class LabelService(
    ApplicationDbContext dbContext,
    ITeamAccessService teamAccessService) : ILabelService
{
    public async Task<LabelOperationResult<LabelResponse>> CreateAsync(
        Guid teamId,
        Guid userId,
        string name,
        string color,
        CancellationToken cancellationToken)
    {
        var accessStatus = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus != TeamAccessStatus.Owner)
        {
            var failureStatus = accessStatus == TeamAccessStatus.TeamNotFound
                ? TeamAccessStatus.TeamNotFound
                : TeamAccessStatus.Forbidden;
            return new LabelOperationResult<LabelResponse>(failureStatus, null);
        }

        var label = new Label
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Name = name,
            Color = color
        };

        dbContext.Labels.Add(label);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new LabelOperationResult<LabelResponse>(
            TeamAccessStatus.Owner,
            ToResponse(label));
    }

    public async Task<LabelOperationResult<LabelListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus is TeamAccessStatus.TeamNotFound or TeamAccessStatus.Forbidden)
        {
            return new LabelOperationResult<LabelListResponse>(accessStatus, null);
        }

        var labels = await dbContext.Labels
            .AsNoTracking()
            .Where(label => label.TeamId == teamId)
            .OrderBy(label => label.Name)
            .ThenBy(label => label.Id)
            .ToListAsync(cancellationToken);

        return new LabelOperationResult<LabelListResponse>(
            accessStatus,
            new LabelListResponse(labels.Select(ToResponse).ToArray()));
    }

    private static LabelResponse ToResponse(Label label)
    {
        return new LabelResponse(label.Id, label.TeamId, label.Name, label.Color);
    }
}
