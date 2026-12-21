using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using TaskTracker.Api.Contracts;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Api.Endpoints;

public static class AuthenticationEndpoints
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    public static IEndpointRouteBuilder MapAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/auth/register", RegisterAsync)
            .AllowAnonymous()
            .WithName("RegisterUser")
            .WithSummary("Register a new user account.")
            .WithDescription("Creates a user account without signing the user in.")
            .Produces<UserResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        endpoints.MapPost("/api/auth/login", LoginAsync)
            .AllowAnonymous()
            .WithName("LoginUser")
            .WithSummary("Sign in an existing user.")
            .WithDescription("Authenticates with email and password and issues the application cookie.")
            .Produces<UserResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        endpoints.MapPost("/api/auth/logout", LogoutAsync)
            .RequireAuthorization()
            .WithName("LogoutUser")
            .WithSummary("Sign out the current user.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized);

        endpoints.MapGet("/api/auth/me", GetCurrentUserAsync)
            .RequireAuthorization()
            .WithName("GetCurrentUser")
            .WithSummary("Get the current user.")
            .WithDescription("Returns the public information for the authenticated user.")
            .Produces<UserResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }

    private static async Task<Results<Ok<UserResponse>, UnauthorizedHttpResult>> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.GetUserAsync(principal);
        return user is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(new UserResponse(user.Id, user.Email!, user.UserName!));
    }

    private static async Task<Results<Ok<UserResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            return InvalidCredentials();
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: false);
        if (!result.Succeeded)
        {
            return InvalidCredentials();
        }

        return TypedResults.Ok(new UserResponse(user.Id, user.Email!, user.UserName!));
    }

    private static async Task<NoContent> LogoutAsync(
        SignInManager<ApplicationUser> signInManager,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await signInManager.SignOutAsync();
        return TypedResults.NoContent();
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

    private static ProblemHttpResult InvalidCredentials()
    {
        return TypedResults.Problem(
            detail: InvalidCredentialsMessage,
            statusCode: StatusCodes.Status401Unauthorized);
    }
}
