using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskTracker.Api.Contracts;
using TaskTracker.Api.Services;
using TaskTracker.Core.Enums;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public sealed class TeamCreationEndpointTests : IDisposable
{
    private const string TeamPath = "/api/teams";
    private const string Password = "SecurePass123!";

    private readonly TestApplicationFactory _factory = new("Testing");

    public TeamCreationEndpointTests()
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
    public async Task CreateTeamPersistsTeamAndOwnerMembershipForAuthenticatedCreator()
    {
        var creator = await CreateUserAsync("creator@example.com", "creator");
        var otherUser = await CreateUserAsync("other@example.com", "other");
        using var client = CreateClient(handleCookies: true);
        using var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = creator.Email!, Password = Password });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var response = await client.PostAsJsonAsync(TeamPath, new
        {
            name = "Team",
            description = "Team description",
            creatorId = otherUser.Id
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var teamResponse = await response.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(teamResponse);
        Assert.Equal($"/api/teams/{teamResponse.Id}", response.Headers.Location?.OriginalString);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var storedTeam = await context.Teams.SingleAsync(team => team.Id == teamResponse.Id);
        var ownerMembership = await context.TeamMembers.SingleAsync(
            member => member.TeamId == teamResponse.Id);

        Assert.Equal("Team", storedTeam.Name);
        Assert.Equal("Team description", storedTeam.Description);
        Assert.Equal(teamResponse.Id, ownerMembership.TeamId);
        Assert.Equal(creator.Id, ownerMembership.UserId);
        Assert.NotEqual(otherUser.Id, ownerMembership.UserId);
        Assert.Equal(TeamRole.Owner, ownerMembership.Role);
        Assert.Equal(1, await context.Teams.CountAsync());
        Assert.Equal(1, await context.TeamMembers.CountAsync());
    }

    [Fact]
    public async Task CreateTeamRequiresAuthentication()
    {
        using var client = CreateClient();

        using var response = await client.PostAsJsonAsync(TeamPath, new
        {
            name = "Team",
            description = "Team description"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task FailedOwnerMembershipInsertDoesNotPersistTeam()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER FailTeamMemberInsert
            BEFORE INSERT ON TeamMembers
            BEGIN
                SELECT RAISE(ABORT, 'Simulated membership insert failure');
            END;
            """);
        var service = new TeamCreationService(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => service.CreateAsync(
            "Team",
            "Team description",
            Guid.NewGuid(),
            CancellationToken.None));

        Assert.Equal(0, await context.Teams.AsNoTracking().CountAsync());
        Assert.Equal(0, await context.TeamMembers.AsNoTracking().CountAsync());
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
