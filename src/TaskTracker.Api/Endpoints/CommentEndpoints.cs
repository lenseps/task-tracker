using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class CommentEndpoints
{
    public static IEndpointRouteBuilder MapCommentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/tasks/{taskId:guid}/comments", CreateAsync)
            .RequireAuthorization()
            .WithName("CreateComment")
            .WithSummary("Create a comment on a task.")
            .WithDescription("Creates a comment if the authenticated user belongs to the task's team.")
            .Produces<CommentResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/tasks/{taskId:guid}/comments", GetForTaskAsync)
            .RequireAuthorization()
            .WithName("GetTaskComments")
            .WithSummary("List comments on a task.")
            .WithDescription("Returns comments if the authenticated user belongs to the task's team.")
            .Produces<CommentListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/api/comments/{commentId:guid}", DeleteAsync)
            .RequireAuthorization()
            .WithName("DeleteComment")
            .WithSummary("Delete a comment.")
            .WithDescription("Deletes a comment if the authenticated user belongs to the comment's task team.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<
        Created<CommentResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> CreateAsync(
        Guid taskId,
        CreateCommentRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await commentService.CreateAsync(
            taskId,
            user.Id,
            request.Content,
            cancellationToken);

        if (result.Status == CommentOperationStatus.TaskNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == CommentOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var comment = result.Value
            ?? throw new InvalidOperationException("Comment creation succeeded without a comment response.");
        return TypedResults.Created($"/api/tasks/{taskId}/comments/{comment.Id}", comment);
    }

    private static async Task<Results<
        Ok<CommentListResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetForTaskAsync(
        Guid taskId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await commentService.GetForTaskAsync(taskId, user.Id, cancellationToken);
        if (result.Status == CommentOperationStatus.TaskNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == CommentOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var comments = result.Value
            ?? throw new InvalidOperationException("Comment listing succeeded without a response.");
        return TypedResults.Ok(comments);
    }

    private static async Task<Results<
        NoContent,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> DeleteAsync(
        Guid commentId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ICommentService commentService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var status = await commentService.DeleteAsync(commentId, user.Id, cancellationToken);
        if (status == CommentOperationStatus.CommentNotFound)
        {
            return TypedResults.NotFound();
        }

        if (status == CommentOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        return TypedResults.NoContent();
    }
}
