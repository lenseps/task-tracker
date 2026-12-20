using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskTracker.Api.Contracts;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public sealed class LoginLogoutEndpointTests : IDisposable
{
    private const string LoginPath = "/api/auth/login";
    private const string LogoutPath = "/api/auth/logout";
    private const string Email = "alex@example.com";
    private const string Password = "SecurePass123!";
    private const string UserName = "alex";

    private readonly TestApplicationFactory _factory = new("Testing");

    public LoginLogoutEndpointTests()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Same(_factory.Connection, context.Database.GetDbConnection());
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _factory.Dispose();
    }

    [Fact]
    public async Task LoginIssuesCookieAndAuthenticatesProtectedRequests()
    {
        await CreateUserAsync();
        using var client = CreateClient(handleCookies: true);

        using var response = await LoginAsync(client, Email, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase) &&
            cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
        var userResponse = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(userResponse);
        Assert.NotEqual(Guid.Empty, userResponse.Id);
        Assert.Equal(Email, userResponse.Email);
        Assert.Equal(UserName, userResponse.UserName);
        var responseBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", responseBody, StringComparison.OrdinalIgnoreCase);

        using var protectedResponse = await client.GetAsync("/test/protected");
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task LoginReturnsTheSameGenericErrorForUnknownEmailAndInvalidPassword()
    {
        await CreateUserAsync();
        using var client = CreateClient();

        using var invalidPasswordResponse = await LoginAsync(client, Email, "WrongPass123!");
        using var unknownEmailResponse = await LoginAsync(client, "unknown@example.com", Password);

        Assert.Equal(HttpStatusCode.Unauthorized, invalidPasswordResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmailResponse.StatusCode);
        Assert.Equal(
            await GetProblemDetailAsync(invalidPasswordResponse),
            await GetProblemDetailAsync(unknownEmailResponse));
        Assert.Equal("Invalid email or password.", await GetProblemDetailAsync(invalidPasswordResponse));
    }

    [Fact]
    public async Task LoginRejectsMissingRequiredFields()
    {
        using var client = CreateClient();
        using var response = await client.PostAsJsonAsync(LoginPath, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorBody = await response.Content.ReadAsStringAsync();
        Assert.Contains("email", errorBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("password", errorBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LogoutClearsCookieAndRevokesProtectedAccess()
    {
        await CreateUserAsync();
        using var client = CreateClient(handleCookies: true);
        using var loginResponse = await LoginAsync(client, Email, Password);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var authenticatedResponse = await client.GetAsync("/test/protected");
        Assert.Equal(HttpStatusCode.OK, authenticatedResponse.StatusCode);

        using var logoutResponse = await client.PostAsync(LogoutPath, content: null);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.Contains(logoutResponse.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase));

        using var protectedResponse = await client.GetAsync("/test/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task LogoutRequiresAuthentication()
    {
        using var client = CreateClient();

        using var response = await client.PostAsync(LogoutPath, content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private HttpClient CreateClient(bool handleCookies = false)
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies
        });
    }

    private async Task CreateUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = Email,
            UserName = UserName
        };

        var result = await userManager.CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        return client.PostAsJsonAsync(LoginPath, new LoginRequest
        {
            Email = email,
            Password = password
        });
    }

    private static async Task<string?> GetProblemDetailAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("detail").GetString();
    }
}
