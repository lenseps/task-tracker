using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class TaskEndpoints
{
    public static IEndpointRouteBuilder MapTaskEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/projects/{projectId:guid}/tasks", CreateAsync)
            .RequireAuthorization()
            .WithName("CreateTask")
            .WithSummary("Create a task in a project.")
            .WithDescription("Creates a task if the authenticated user belongs to the project's team.")
            .Produces<TaskResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/projects/{projectId:guid}/tasks", GetForProjectAsync)
            .RequireAuthorization()
            .WithName("GetProjectTasks")
            .WithSummary("List tasks in a project.")
            .WithDescription("Returns tasks if the authenticated user belongs to the project's team.")
            .Produces<TaskListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/tasks", SearchAsync)
            .RequireAuthorization()
            .WithName("SearchTasks")
            .WithSummary("Search and filter accessible tasks.")
            .WithDescription("Filters tasks from teams where the authenticated user is a member. Supplied filters are combined.")
            .Produces<TaskListResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapPut("/api/tasks/{taskId:guid}", UpdateAsync)
            .RequireAuthorization()
            .WithName("UpdateTask")
            .WithSummary("Update a task.")
            .WithDescription("Updates mutable task fields for a team member. Assignees must belong to the project's team.")
            .Produces<TaskResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/api/tasks/{taskId:guid}", DeleteAsync)
            .RequireAuthorization()
            .WithName("DeleteTask")
            .WithSummary("Delete a task.")
            .WithDescription("Deletes a task for a team Owner or Member.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<
        Created<TaskResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult,
        ValidationProblem>> CreateAsync(
        Guid projectId,
        CreateTaskRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskService taskService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await taskService.CreateAsync(
            projectId,
            user.Id,
            request.Title,
            request.Description,
            request.AssigneeId,
            request.Status,
            request.DueDate,
            cancellationToken);

        if (result.Status == TaskOperationStatus.ProjectNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TaskOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        if (result.Status == TaskOperationStatus.InvalidAssignee)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.AssigneeId)] = ["Assignee must be a member of the project's team."]
            });
        }

        var task = result.Value
            ?? throw new InvalidOperationException("Task creation succeeded without a task response.");
        return TypedResults.Created($"/api/projects/{projectId}/tasks/{task.Id}", task);
    }

    private static async Task<Results<
        Ok<TaskListResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetForProjectAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskService taskService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await taskService.GetForProjectAsync(projectId, user.Id, cancellationToken);
        if (result.Status == TaskOperationStatus.ProjectNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TaskOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var tasks = result.Value
            ?? throw new InvalidOperationException("Task listing succeeded without a response.");
        return TypedResults.Ok(tasks);
    }

    private static async Task<Results<
        Ok<TaskListResponse>,
        ValidationProblem,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> SearchAsync(
        [AsParameters] TaskSearchRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskService taskService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await taskService.SearchAsync(user.Id, request, cancellationToken);
        if (result.Status is TaskOperationStatus.ProjectNotFound or TaskOperationStatus.LabelNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TaskOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        if (result.Status == TaskOperationStatus.InvalidStatus)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Status)] = ["Status must be Todo, InProgress, Review, or Done."]
            });
        }

        if (result.Status == TaskOperationStatus.InvalidDateRange)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.DueDateFrom)] = ["DueDateFrom must be earlier than or equal to DueDateTo."]
            });
        }

        var tasks = result.Value
            ?? throw new InvalidOperationException("Task search succeeded without a task list response.");
        return TypedResults.Ok(tasks);
    }

    private static async Task<Results<
        Ok<TaskResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult,
        ValidationProblem>> UpdateAsync(
        Guid taskId,
        UpdateTaskRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskService taskService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await taskService.UpdateAsync(
            taskId,
            user.Id,
            request.Title,
            request.Description,
            request.Status,
            request.AssigneeId,
            request.DueDate,
            cancellationToken);

        if (result.Status is TaskOperationStatus.TaskNotFound or TaskOperationStatus.ProjectNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TaskOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        if (result.Status == TaskOperationStatus.InvalidAssignee)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.AssigneeId)] = ["Assignee must be a member of the task's team."]
            });
        }

        var task = result.Value
            ?? throw new InvalidOperationException("Task update succeeded without a task response.");
        return TypedResults.Ok(task);
    }

    private static async Task<Results<
        NoContent,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> DeleteAsync(
        Guid taskId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITaskService taskService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var status = await taskService.DeleteAsync(taskId, user.Id, cancellationToken);
        if (status is TaskOperationStatus.TaskNotFound or TaskOperationStatus.ProjectNotFound)
        {
            return TypedResults.NotFound();
        }

        if (status == TaskOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        return TypedResults.NoContent();
    }
}
