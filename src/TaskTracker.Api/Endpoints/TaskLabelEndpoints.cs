using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class TaskLabelEndpoints
{
    public static IEndpointRouteBuilder MapTaskLabelEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/tasks/{taskId:guid}/labels/{labelId:guid}", AssignAsync)
            .RequireAuthorization()
            .WithName("AssignTaskLabel")
            .WithSummary("Assign a label to a task.")
            .WithDescription("Assigns a label from the task's team to the task. Team Owners and Members may assign labels.")
            .Produces<LabelResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        endpoints.MapDelete("/api/tasks/{taskId:guid}/labels/{labelId:guid}", RemoveAsync)
            .RequireAuthorization()
            .WithName("RemoveTaskLabel")
            .WithSummary("Remove a label from a task.")
            .WithDescription("Removes only the task-label association. The label itself is retained.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/tasks/{taskId:guid}/labels", GetForTaskAsync)
            .RequireAuthorization()
            .WithName("GetTaskLabels")
            .WithSummary("List labels assigned to a task.")
            .WithDescription("Returns task labels to members of the task's team.")
            .Produces<LabelListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<
        Created<LabelResponse>,
        Conflict,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> AssignAsync(
        Guid taskId,
        Guid labelId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskLabelService taskLabelService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await taskLabelService.AssignAsync(
            taskId,
            labelId,
            user.Id,
            cancellationToken);
        if (result.Status is TaskLabelOperationStatus.TaskNotFound or TaskLabelOperationStatus.LabelNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TaskLabelOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        if (result.Status == TaskLabelOperationStatus.AlreadyAssigned)
        {
            return TypedResults.Conflict();
        }

        var label = result.Value
            ?? throw new InvalidOperationException("Label assignment succeeded without a label response.");
        return TypedResults.Created($"/api/tasks/{taskId}/labels/{labelId}", label);
    }

    private static async Task<Results<
        NoContent,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> RemoveAsync(
        Guid taskId,
        Guid labelId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskLabelService taskLabelService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var status = await taskLabelService.RemoveAsync(
            taskId,
            labelId,
            user.Id,
            cancellationToken);
        if (status is TaskLabelOperationStatus.TaskNotFound
            or TaskLabelOperationStatus.LabelNotFound
            or TaskLabelOperationStatus.AssociationNotFound)
        {
            return TypedResults.NotFound();
        }

        if (status == TaskLabelOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<
        Ok<LabelListResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetForTaskAsync(
        Guid taskId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskLabelService taskLabelService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await taskLabelService.GetForTaskAsync(taskId, user.Id, cancellationToken);
        if (result.Status == TaskLabelOperationStatus.TaskNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TaskLabelOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var labels = result.Value
            ?? throw new InvalidOperationException("Task-label listing succeeded without a response.");
        return TypedResults.Ok(labels);
    }
}
