using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class ProjectEndpoints
{
    public static IEndpointRouteBuilder MapProjectEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/teams/{teamId:guid}/projects", CreateAsync)
            .RequireAuthorization()
            .WithName("CreateProject")
            .WithSummary("Create a project in a team.")
            .WithDescription("Creates a project for the specified team if the user is a team member.")
            .Produces<ProjectResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/teams/{teamId:guid}/projects", GetForTeamAsync)
            .RequireAuthorization()
            .WithName("GetTeamProjects")
            .WithSummary("List projects in a team.")
            .WithDescription("Returns projects for the specified team if the user is a team member.")
            .Produces<ProjectListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapPut("/api/projects/{projectId:guid}", UpdateAsync)
            .RequireAuthorization()
            .WithName("UpdateProject")
            .WithSummary("Update a project.")
            .WithDescription("Updates a project's name and description. Only a team Owner may make changes.")
            .Produces<ProjectResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/api/projects/{projectId:guid}", DeleteAsync)
            .RequireAuthorization()
            .WithName("DeleteProject")
            .WithSummary("Delete a project and its related task data.")
            .WithDescription("Deletes a project and its dependent tasks, comments, and task-label links. Only a team Owner may delete it.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<
        Created<ProjectResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> CreateAsync(
        Guid teamId,
        CreateProjectRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        IProjectService projectService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await projectService.CreateAsync(
            teamId,
            user.Id,
            request.Name,
            request.Description,
            cancellationToken);

        if (result.Status == ProjectOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == ProjectOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var project = result.Value
            ?? throw new InvalidOperationException("Project creation succeeded without a project response.");
        return TypedResults.Created($"/api/teams/{teamId}/projects/{project.Id}", project);
    }

    private static async Task<Results<
        Ok<ProjectListResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetForTeamAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        IProjectService projectService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await projectService.GetForTeamAsync(teamId, user.Id, cancellationToken);
        if (result.Status == ProjectOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == ProjectOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var projects = result.Value
            ?? throw new InvalidOperationException("Project listing succeeded without a response.");
        return TypedResults.Ok(projects);
    }

    private static async Task<Results<
        Ok<ProjectResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> UpdateAsync(
        Guid projectId,
        UpdateProjectRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        IProjectService projectService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await projectService.UpdateAsync(
            projectId,
            user.Id,
            request.Name,
            request.Description,
            cancellationToken);

        if (result.Status is ProjectOperationStatus.ProjectNotFound or ProjectOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == ProjectOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var project = result.Value
            ?? throw new InvalidOperationException("Project update succeeded without a project response.");
        return TypedResults.Ok(project);
    }

    private static async Task<Results<
        NoContent,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> DeleteAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        IProjectService projectService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var status = await projectService.DeleteAsync(projectId, user.Id, cancellationToken);
        if (status is ProjectOperationStatus.ProjectNotFound or ProjectOperationStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (status == ProjectOperationStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        return TypedResults.NoContent();
    }
}
