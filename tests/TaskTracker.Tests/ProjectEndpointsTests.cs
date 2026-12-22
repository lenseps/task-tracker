using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskTracker.Api.Contracts;
using TaskTracker.Core.Entities;
using TaskTracker.Core.Enums;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public sealed class ProjectEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public ProjectEndpointsTests()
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
    public async Task TeamOwnerCanCreateAndListProjectsForRouteTeam()
    {
        var user = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(user.Id, TeamRole.Owner);
        using var client = await CreateAuthenticatedClientAsync(user);

        using var createResponse = await client.PostAsJsonAsync(
            ProjectsPath(team.Id),
            new
            {
                name = "Project",
                description = "Project description",
                teamId = Guid.NewGuid()
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdProject = await createResponse.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(createdProject);
        Assert.Equal(team.Id, createdProject.TeamId);
        Assert.Equal("Project", createdProject.Name);
        Assert.Equal("Project description", createdProject.Description);
        Assert.Equal(
            $"/api/teams/{team.Id}/projects/{createdProject.Id}",
            createResponse.Headers.Location?.OriginalString);

        using var listResponse = await client.GetAsync(ProjectsPath(team.Id));

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var projectList = await listResponse.Content.ReadFromJsonAsync<ProjectListResponse>();
        Assert.NotNull(projectList);
        var listedProject = Assert.Single(projectList.Projects);
        Assert.Equal(createdProject, listedProject);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persistedProject = await context.Projects.SingleAsync(
            project => project.Id == createdProject.Id);
        Assert.Equal(team.Id, persistedProject.TeamId);
        Assert.Equal(createdProject.Name, persistedProject.Name);
        Assert.Equal(createdProject.Description, persistedProject.Description);
    }

    [Fact]
    public async Task TeamMemberCannotCreateProjectsButCanListThem()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(owner.Id, TeamRole.Owner);
        await AddTeamMemberAsync(team.Id, member.Id);
        using var ownerClient = await CreateAuthenticatedClientAsync(owner);

        using var ownerCreateResponse = await ownerClient.PostAsJsonAsync(
            ProjectsPath(team.Id),
            new { name = "Project", description = "Project description" });
        Assert.Equal(HttpStatusCode.Created, ownerCreateResponse.StatusCode);

        using var memberClient = await CreateAuthenticatedClientAsync(member);
        using var memberCreateResponse = await memberClient.PostAsJsonAsync(
            ProjectsPath(team.Id),
            new { name = "Forbidden", description = "Should not be saved" });
        using var memberListResponse = await memberClient.GetAsync(ProjectsPath(team.Id));

        Assert.Equal(HttpStatusCode.Forbidden, memberCreateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, memberListResponse.StatusCode);
        var projects = await memberListResponse.Content.ReadFromJsonAsync<ProjectListResponse>();
        Assert.NotNull(projects);
        Assert.Equal("Project", Assert.Single(projects.Projects).Name);
    }

    [Fact]
    public async Task NonMemberCannotCreateOrListTeamProjects()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var team = await CreateTeamWithMemberAsync(owner.Id);
        var nonMember = await CreateUserAsync("nonmember@example.com", "nonmember");
        using var client = await CreateAuthenticatedClientAsync(nonMember);

        using var createResponse = await client.PostAsJsonAsync(
            ProjectsPath(team.Id),
            new { name = "Forbidden", description = "Should not be saved" });
        using var listResponse = await client.GetAsync(ProjectsPath(team.Id));

        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Projects.ToListAsync());
    }

    [Fact]
    public async Task MissingTeamReturnsNotFoundForCreateAndList()
    {
        var user = await CreateUserAsync("user@example.com", "user");
        using var client = await CreateAuthenticatedClientAsync(user);
        var missingTeamId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            ProjectsPath(missingTeamId),
            new { name = "Project", description = "Project description" });
        using var listResponse = await client.GetAsync(ProjectsPath(missingTeamId));

        Assert.Equal(HttpStatusCode.NotFound, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateAndListProjectsRequireAuthentication()
    {
        using var client = CreateClient();
        var teamId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            ProjectsPath(teamId),
            new { name = "Project", description = "Project description" });
        using var listResponse = await client.GetAsync(ProjectsPath(teamId));

        Assert.Equal(HttpStatusCode.Unauthorized, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateProjectRejectsMissingRequiredFields()
    {
        var user = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(user.Id);
        using var client = await CreateAuthenticatedClientAsync(user);

        using var response = await client.PostAsJsonAsync(ProjectsPath(team.Id), new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string ProjectsPath(Guid teamId)
    {
        return $"/api/teams/{teamId}/projects";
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

    private async Task<HttpClient> CreateAuthenticatedClientAsync(ApplicationUser user)
    {
        var client = CreateClient(handleCookies: true);
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = user.Email!, Password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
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

    private async Task<Team> CreateTeamWithMemberAsync(Guid userId, TeamRole role = TeamRole.Member)
    {
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Team",
            Description = "Team description",
            CreatedAt = DateTime.UtcNow
        };
        var member = new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = userId,
            Role = role,
            JoinedAt = DateTime.UtcNow
        };

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AddRange(team, member);
        await context.SaveChangesAsync();
        return team;
    }

    private async Task AddTeamMemberAsync(Guid teamId, Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.TeamMembers.Add(new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            UserId = userId,
            Role = TeamRole.Member,
            JoinedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }
}
