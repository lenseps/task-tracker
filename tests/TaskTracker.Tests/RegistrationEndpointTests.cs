using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskTracker.Api.Contracts;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public sealed class RegistrationEndpointTests : IDisposable
{
    private const string RegistrationPath = "/api/auth/register";
    private readonly TestApplicationFactory _factory = new("Testing");

    public RegistrationEndpointTests()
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
    public async Task RegisterCreatesUserAndDoesNotSignIn()
    {
        const string email = "alex@example.com";
        const string password = "SecurePass123!";
        const string userName = "alex";
        using var client = CreateClient();

        using var response = await RegisterAsync(client, email, password, userName);

        var responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, responseBody);
        var createdUser = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(createdUser);
        Assert.NotEqual(Guid.Empty, createdUser.Id);
        Assert.Equal(email, createdUser.Email);
        Assert.Equal(userName, createdUser.UserName);
        Assert.Equal($"/api/users/{createdUser.Id}", response.Headers.Location?.OriginalString);
        Assert.False(response.Headers.Contains("Set-Cookie"));

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var storedUser = await context.Users.SingleAsync(user => user.Id == createdUser.Id);
            Assert.Equal(email, storedUser.Email);
            Assert.Equal(userName, storedUser.UserName);
            Assert.NotEqual(password, storedUser.PasswordHash);
            Assert.True(await scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>()
                .CheckPasswordAsync(storedUser, password));
        }

        using var protectedResponse = await client.GetAsync("/test/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task RegisterRejectsMissingRequiredFields()
    {
        using var client = CreateClient();
        using var response = await client.PostAsJsonAsync(RegistrationPath, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorBody = await response.Content.ReadAsStringAsync();
        Assert.Contains("email", errorBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("password", errorBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("username", errorBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisterRejectsInvalidEmail()
    {
        using var client = CreateClient();
        using var response = await RegisterAsync(client, "not-an-email", "SecurePass123!", "alex");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "email",
            await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisterRejectsPasswordThatDoesNotMeetIdentityPolicy()
    {
        using var client = CreateClient();
        using var response = await RegisterAsync(client, "alex@example.com", "weak", "alex");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "password",
            await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisterRejectsDuplicateEmail()
    {
        using var client = CreateClient();
        using var firstResponse = await RegisterAsync(client, "alex@example.com", "SecurePass123!", "alex");
        using var duplicateResponse = await RegisterAsync(
            client,
            "alex@example.com",
            "SecurePass123!",
            "alex-two");

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
        Assert.Contains(
            "email",
            await duplicateResponse.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    private HttpClient CreateClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
    }

    private static Task<HttpResponseMessage> RegisterAsync(
        HttpClient client,
        string email,
        string password,
        string userName)
    {
        return client.PostAsJsonAsync(RegistrationPath, new RegisterRequest
        {
            Email = email,
            Password = password,
            UserName = userName
        });
    }
}
