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
        endpoints.MapPost("/api/teams", CreateAsync)
            .RequireAuthorization()
            .WithName("CreateTeam")
            .WithSummary("Create a team.")
            .WithDescription("Creates a team and makes the authenticated user its owner.")
            .Produces<TeamResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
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
}
