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
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new LabelOperationResult<LabelResponse>(LabelOperationStatus.TeamNotFound, null);
        }

        if (accessStatus != TeamAccessStatus.Owner)
        {
            return new LabelOperationResult<LabelResponse>(LabelOperationStatus.Forbidden, null);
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
            LabelOperationStatus.Success,
            ToResponse(label));
    }

    public async Task<LabelOperationResult<LabelResponse>> UpdateAsync(
        Guid labelId,
        Guid userId,
        string name,
        string color,
        CancellationToken cancellationToken)
    {
        var label = await dbContext.Labels
            .SingleOrDefaultAsync(item => item.Id == labelId, cancellationToken);
        if (label is null)
        {
            return new LabelOperationResult<LabelResponse>(LabelOperationStatus.LabelNotFound, null);
        }

        var accessStatus = await teamAccessService.GetStatusAsync(
            label.TeamId,
            userId,
            cancellationToken);
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new LabelOperationResult<LabelResponse>(LabelOperationStatus.TeamNotFound, null);
        }

        if (accessStatus != TeamAccessStatus.Owner)
        {
            return new LabelOperationResult<LabelResponse>(LabelOperationStatus.Forbidden, null);
        }

        label.Name = name;
        label.Color = color;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new LabelOperationResult<LabelResponse>(LabelOperationStatus.Success, ToResponse(label));
    }

    public async Task<LabelOperationResult<LabelListResponse>> GetForTeamAsync(
        Guid teamId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var accessStatus = await teamAccessService.GetStatusAsync(teamId, userId, cancellationToken);
        if (accessStatus == TeamAccessStatus.TeamNotFound)
        {
            return new LabelOperationResult<LabelListResponse>(LabelOperationStatus.TeamNotFound, null);
        }

        if (accessStatus == TeamAccessStatus.Forbidden)
        {
            return new LabelOperationResult<LabelListResponse>(LabelOperationStatus.Forbidden, null);
        }

        var labels = await dbContext.Labels
            .AsNoTracking()
            .Where(label => label.TeamId == teamId)
            .OrderBy(label => label.Name)
            .ThenBy(label => label.Id)
            .ToListAsync(cancellationToken);

        return new LabelOperationResult<LabelListResponse>(
            LabelOperationStatus.Success,
            new LabelListResponse(labels.Select(ToResponse).ToArray()));
    }

    private static LabelResponse ToResponse(Label label)
    {
        return new LabelResponse(label.Id, label.TeamId, label.Name, label.Color);
    }
}
