using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TaskTracker.Api.Contracts;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public sealed class CurrentUserEndpointTests : IDisposable
{
    private const string CurrentUserPath = "/api/auth/me";
    private const string Password = "SecurePass123!";

    private readonly TestApplicationFactory _factory = new("Testing");

    public CurrentUserEndpointTests()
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
    public async Task GetCurrentUserRequiresAuthentication()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(CurrentUserPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InvalidAuthenticationCookieDoesNotAuthorizeProtectedEndpoints()
    {
        using var client = CreateClient();
        var cookieName = _factory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme)
            .Cookie.Name
            ?? throw new InvalidOperationException("The application cookie name is not configured.");
        client.DefaultRequestHeaders.Add("Cookie", $"{cookieName}=not-a-valid-auth-ticket");

        using var currentUserResponse = await client.GetAsync(CurrentUserPath);
        using var logoutResponse = await client.PostAsync("/api/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, currentUserResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, logoutResponse.StatusCode);
    }

    [Fact]
    public async Task GetCurrentUserReturnsAuthenticatedUserWithoutSensitiveIdentityData()
    {
        var otherUser = await CreateUserAsync("other@example.com", "other");
        var expectedUser = await CreateUserAsync("alex@example.com", "alex");
        Assert.NotEqual(otherUser.Id, expectedUser.Id);

        using var client = CreateClient(handleCookies: true);
        using var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest
            {
                Email = expectedUser.Email!,
                Password = Password
            });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var response = await client.GetAsync(CurrentUserPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var userResponse = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(userResponse);
        Assert.Equal(expectedUser.Id, userResponse.Id);
        Assert.Equal(expectedUser.Email, userResponse.Email);
        Assert.Equal(expectedUser.UserName, userResponse.UserName);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var propertyNames = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(new[] { "email", "id", "userName" }, propertyNames);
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

    private async Task<ApplicationUser> CreateUserAsync(string email, string userName)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            UserName = userName
        };

        var result = await userManager.CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
        return user;
    }
}
