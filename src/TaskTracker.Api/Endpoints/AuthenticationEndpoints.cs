using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class AuthenticationEndpoints
{
    public static IEndpointRouteBuilder MapAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/auth/register", RegisterAsync)
            .AllowAnonymous()
            .WithName("RegisterUser")
            .WithSummary("Register a new user account.")
            .WithDescription("Creates a user account without signing the user in.")
            .Produces<UserResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        return endpoints;
    }

    private static async Task<Results<Created<UserResponse>, ValidationProblem>> RegisterAsync(
        RegisterRequest request,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            UserName = request.UserName
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(error => error.Code, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.Description).ToArray(),
                    StringComparer.Ordinal);

            return TypedResults.ValidationProblem(errors);
        }

        var response = new UserResponse(user.Id, request.Email, request.UserName);
        return TypedResults.Created($"/api/users/{user.Id}", response);
    }
}
