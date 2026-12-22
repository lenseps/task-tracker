using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class LabelEndpoints
{
    public static IEndpointRouteBuilder MapLabelEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/teams/{teamId:guid}/labels", CreateAsync)
            .RequireAuthorization()
            .WithName("CreateLabel")
            .WithSummary("Create a label in a team.")
            .WithDescription("Creates a label for the specified team if the user is a team member.")
            .Produces<LabelResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/teams/{teamId:guid}/labels", GetForTeamAsync)
            .RequireAuthorization()
            .WithName("GetTeamLabels")
            .WithSummary("List labels in a team.")
            .WithDescription("Returns labels for the specified team if the user is a team member.")
            .Produces<LabelListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapPut("/api/labels/{labelId:guid}", UpdateAsync)
            .RequireAuthorization()
            .WithName("UpdateLabel")
            .WithSummary("Update a label.")
            .WithDescription("Updates a label's name and color. Only a team Owner may make changes.")
            .Produces<LabelResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<
        Created<LabelResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> CreateAsync(
        Guid teamId,
        CreateLabelRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ILabelService labelService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await labelService.CreateAsync(
            teamId,
            user.Id,
            request.Name,
            request.Color,
            cancellationToken);

        if (result.Status == LabelOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == LabelOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var label = result.Value
            ?? throw new InvalidOperationException("Label creation succeeded without a label response.");
        return TypedResults.Created($"/api/teams/{teamId}/labels/{label.Id}", label);
    }

    private static async Task<Results<
        Ok<LabelListResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetForTeamAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ILabelService labelService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await labelService.GetForTeamAsync(teamId, user.Id, cancellationToken);
        if (result.Status == LabelOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == LabelOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var labels = result.Value
            ?? throw new InvalidOperationException("Label listing succeeded without a response.");
        return TypedResults.Ok(labels);
    }

    private static async Task<Results<
        Ok<LabelResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> UpdateAsync(
        Guid labelId,
        UpdateLabelRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ILabelService labelService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await labelService.UpdateAsync(
            labelId,
            user.Id,
            request.Name,
            request.Color,
            cancellationToken);
        if (result.Status is LabelOperationStatus.LabelNotFound or LabelOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == LabelOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var label = result.Value
            ?? throw new InvalidOperationException("Label update succeeded without a label response.");
        return TypedResults.Ok(label);
    }
}
