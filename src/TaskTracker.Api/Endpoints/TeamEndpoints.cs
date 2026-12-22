using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class TeamEndpoints
{
    public static IEndpointRouteBuilder MapTeamEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/teams", GetTeamsAsync)
            .RequireAuthorization()
            .WithName("GetTeams")
            .WithSummary("List the current user's teams.")
            .Produces<TeamListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapPost("/api/teams", CreateAsync)
            .RequireAuthorization()
            .WithName("CreateTeam")
            .WithSummary("Create a team.")
            .WithDescription("Creates a team and makes the authenticated user its owner.")
            .Produces<TeamResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapGet("/api/teams/{teamId:guid}", GetTeamAsync)
            .RequireAuthorization()
            .WithName("GetTeam")
            .WithSummary("Get team details.")
            .Produces<TeamResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/teams/{teamId:guid}/members", GetMembersAsync)
            .RequireAuthorization()
            .WithName("GetTeamMembers")
            .WithSummary("List team members.")
            .Produces<TeamMemberListResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        endpoints.MapPost("/api/teams/{teamId:guid}/members", AddMemberAsync)
            .RequireAuthorization()
            .WithName("AddTeamMember")
            .WithSummary("Add a registered user to a team.")
            .Produces<TeamMemberResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        endpoints.MapDelete("/api/teams/{teamId:guid}/members/{userId:guid}", RemoveMemberAsync)
            .RequireAuthorization()
            .WithName("RemoveTeamMember")
            .WithSummary("Remove a member from a team.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static async Task<Results<Ok<TeamListResponse>, UnauthorizedHttpResult>> GetTeamsAsync(
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITeamManagementService teamManagementService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var teams = await teamManagementService.GetTeamsAsync(user.Id, cancellationToken);
        return TypedResults.Ok(teams);
    }

    private static async Task<Results<Created<TeamResponse>, UnauthorizedHttpResult>> CreateAsync(
        CreateTeamRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITeamCreationService teamCreationService,
        CancellationToken cancellationToken)
    {
        var creator = await userManager.GetUserAsync(principal);
        if (creator is null)
        {
            return TypedResults.Unauthorized();
        }

        var team = await teamCreationService.CreateAsync(
            request.Name,
            request.Description,
            creator.Id,
            cancellationToken);

        return TypedResults.Created($"/api/teams/{team.Id}", team);
    }

    private static async Task<Results<
        Ok<TeamResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetTeamAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITeamManagementService teamManagementService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await teamManagementService.GetTeamAsync(teamId, user.Id, cancellationToken);
        if (result.Status == TeamManagementStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TeamManagementStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var team = result.Value
            ?? throw new InvalidOperationException("Team lookup succeeded without a team response.");
        return TypedResults.Ok(team);
    }

    private static async Task<Results<
        Ok<TeamMemberListResponse>,
        NotFound,
        ForbidHttpResult,
        UnauthorizedHttpResult>> GetMembersAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITeamManagementService teamManagementService,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await teamManagementService.GetMembersAsync(teamId, user.Id, cancellationToken);
        if (result.Status == TeamManagementStatus.TeamNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TeamManagementStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        var members = result.Value
            ?? throw new InvalidOperationException("Member listing succeeded without a response.");
        return TypedResults.Ok(members);
    }

    private static async Task<Results<
        Created<TeamMemberResponse>,
        NotFound,
        Conflict,
        ForbidHttpResult,
        UnauthorizedHttpResult>> AddMemberAsync(
        Guid teamId,
        AddTeamMemberRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITeamManagementService teamManagementService,
        CancellationToken cancellationToken)
    {
        var actor = await userManager.GetUserAsync(principal);
        if (actor is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await teamManagementService.AddMemberAsync(
            teamId,
            actor.Id,
            request.Email,
            cancellationToken);
        if (result.Status is TeamManagementStatus.TeamNotFound or TeamManagementStatus.UserNotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == TeamManagementStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        if (result.Status == TeamManagementStatus.AlreadyMember)
        {
            return TypedResults.Conflict();
        }

        var member = result.Value
            ?? throw new InvalidOperationException("Member addition succeeded without a member response.");
        return TypedResults.Created($"/api/teams/{teamId}/members/{member.UserId}", member);
    }

    private static async Task<Results<
        NoContent,
        NotFound,
        Conflict,
        ForbidHttpResult,
        UnauthorizedHttpResult>> RemoveMemberAsync(
        Guid teamId,
        Guid userId,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        ITeamManagementService teamManagementService,
        CancellationToken cancellationToken)
    {
        var actor = await userManager.GetUserAsync(principal);
        if (actor is null)
        {
            return TypedResults.Unauthorized();
        }

        var status = await teamManagementService.RemoveMemberAsync(
            teamId,
            actor.Id,
            userId,
            cancellationToken);
        if (status is TeamManagementStatus.TeamNotFound or TeamManagementStatus.MemberNotFound)
        {
            return TypedResults.NotFound();
        }

        if (status == TeamManagementStatus.Forbidden)
        {
            return TypedResults.Forbid();
        }

        if (status == TeamManagementStatus.LastOwner)
        {
            return TypedResults.Conflict();
        }

        return TypedResults.NoContent();
    }
}
