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

public sealed class LabelEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public LabelEndpointsTests()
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
    public async Task TeamOwnerCanCreateAndListLabelsForRouteTeam()
    {
        var user = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(user.Id, TeamRole.Owner);
        using var client = await CreateAuthenticatedClientAsync(user);

        using var createResponse = await client.PostAsJsonAsync(
            LabelsPath(team.Id),
            new
            {
                name = "urgent",
                color = "not-a-color-format",
                teamId = Guid.NewGuid()
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdLabel = await createResponse.Content.ReadFromJsonAsync<LabelResponse>();
        Assert.NotNull(createdLabel);
        Assert.Equal(team.Id, createdLabel.TeamId);
        Assert.Equal("urgent", createdLabel.Name);
        Assert.Equal("not-a-color-format", createdLabel.Color);
        Assert.Equal(
            $"/api/teams/{team.Id}/labels/{createdLabel.Id}",
            createResponse.Headers.Location?.OriginalString);

        using var listResponse = await client.GetAsync(LabelsPath(team.Id));

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var labelList = await listResponse.Content.ReadFromJsonAsync<LabelListResponse>();
        Assert.NotNull(labelList);
        Assert.Equal(createdLabel, Assert.Single(labelList.Labels));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persistedLabel = await context.Labels.SingleAsync(
            label => label.Id == createdLabel.Id);
        Assert.Equal(team.Id, persistedLabel.TeamId);
        Assert.Equal(createdLabel.Name, persistedLabel.Name);
        Assert.Equal(createdLabel.Color, persistedLabel.Color);
    }

    [Fact]
    public async Task TeamMemberCannotCreateLabelsButCanListThem()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(owner.Id, TeamRole.Owner);
        await AddTeamMemberAsync(team.Id, member.Id);
        using var ownerClient = await CreateAuthenticatedClientAsync(owner);

        using var ownerCreateResponse = await ownerClient.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { name = "urgent", color = "amber" });
        Assert.Equal(HttpStatusCode.Created, ownerCreateResponse.StatusCode);

        using var memberClient = await CreateAuthenticatedClientAsync(member);
        using var memberCreateResponse = await memberClient.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { name = "blocked", color = "blue" });
        using var memberListResponse = await memberClient.GetAsync(LabelsPath(team.Id));

        Assert.Equal(HttpStatusCode.Forbidden, memberCreateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, memberListResponse.StatusCode);
        var labels = await memberListResponse.Content.ReadFromJsonAsync<LabelListResponse>();
        Assert.NotNull(labels);
        Assert.Equal("urgent", Assert.Single(labels.Labels).Name);
    }

    [Fact]
    public async Task NonMemberCannotCreateOrListTeamLabels()
    {
        var member = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(member.Id);
        var nonMember = await CreateUserAsync("nonmember@example.com", "nonmember");
        using var client = await CreateAuthenticatedClientAsync(nonMember);

        using var createResponse = await client.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { name = "blocked", color = "blue" });
        using var listResponse = await client.GetAsync(LabelsPath(team.Id));

        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Labels.ToListAsync());
    }

    [Fact]
    public async Task MissingTeamReturnsNotFoundForCreateAndList()
    {
        var user = await CreateUserAsync("user@example.com", "user");
        using var client = await CreateAuthenticatedClientAsync(user);
        var missingTeamId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            LabelsPath(missingTeamId),
            new { name = "label", color = "blue" });
        using var listResponse = await client.GetAsync(LabelsPath(missingTeamId));

        Assert.Equal(HttpStatusCode.NotFound, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateAndListLabelsRequireAuthentication()
    {
        using var client = CreateClient();
        var teamId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            LabelsPath(teamId),
            new { name = "label", color = "blue" });
        using var listResponse = await client.GetAsync(LabelsPath(teamId));

        Assert.Equal(HttpStatusCode.Unauthorized, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateLabelRejectsMissingRequiredValuesAndExcessiveLengths()
    {
        var user = await CreateUserAsync("member@example.com", "member");
        var team = await CreateTeamWithMemberAsync(user.Id);
        using var client = await CreateAuthenticatedClientAsync(user);

        using var missingValuesResponse = await client.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { });
        using var overlongNameResponse = await client.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { name = new string('n', 101), color = "blue" });
        using var overlongColorResponse = await client.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { name = "label", color = new string('c', 33) });

        Assert.Equal(HttpStatusCode.BadRequest, missingValuesResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overlongNameResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overlongColorResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Labels.ToListAsync());
    }

    [Fact]
    public async Task OwnerCanUpdateLabelAndMembersAndNonMembersCannot()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var nonMember = await CreateUserAsync("nonmember@example.com", "nonmember");
        var team = await CreateTeamWithMemberAsync(owner.Id, TeamRole.Owner);
        await AddTeamMemberAsync(team.Id, member.Id);
        using var ownerClient = await CreateAuthenticatedClientAsync(owner);
        using var memberClient = await CreateAuthenticatedClientAsync(member);
        using var nonMemberClient = await CreateAuthenticatedClientAsync(nonMember);

        using var createResponse = await ownerClient.PostAsJsonAsync(
            LabelsPath(team.Id),
            new { name = "old name", color = "old color" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdLabel = await createResponse.Content.ReadFromJsonAsync<LabelResponse>();
        Assert.NotNull(createdLabel);

        using var updateResponse = await ownerClient.PutAsJsonAsync(
            LabelPath(createdLabel.Id),
            new { name = "updated name", color = "updated color" });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updatedLabel = await updateResponse.Content.ReadFromJsonAsync<LabelResponse>();
        Assert.NotNull(updatedLabel);
        Assert.Equal(createdLabel.Id, updatedLabel.Id);
        Assert.Equal(team.Id, updatedLabel.TeamId);
        Assert.Equal("updated name", updatedLabel.Name);
        Assert.Equal("updated color", updatedLabel.Color);

        using var memberUpdate = await memberClient.PutAsJsonAsync(
            LabelPath(createdLabel.Id),
            new { name = "member edit", color = "member edit" });
        using var nonMemberUpdate = await nonMemberClient.PutAsJsonAsync(
            LabelPath(createdLabel.Id),
            new { name = "external edit", color = "external edit" });
        using var missingUpdate = await ownerClient.PutAsJsonAsync(
            LabelPath(Guid.NewGuid()),
            new { name = "missing", color = "missing" });
        using var invalidUpdate = await ownerClient.PutAsJsonAsync(LabelPath(createdLabel.Id), new { });
        using var overlongNameUpdate = await ownerClient.PutAsJsonAsync(
            LabelPath(createdLabel.Id),
            new { name = new string('n', 101), color = "valid" });
        using var overlongColorUpdate = await ownerClient.PutAsJsonAsync(
            LabelPath(createdLabel.Id),
            new { name = "valid", color = new string('c', 33) });
        using var anonymousClient = CreateClient();
        using var anonymousUpdate = await anonymousClient.PutAsJsonAsync(
            LabelPath(createdLabel.Id),
            new { name = "anonymous", color = "anonymous" });

        Assert.Equal(HttpStatusCode.Forbidden, memberUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, nonMemberUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overlongNameUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overlongColorUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUpdate.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persistedLabel = await context.Labels.SingleAsync(item => item.Id == createdLabel.Id);
        Assert.Equal(team.Id, persistedLabel.TeamId);
        Assert.Equal("updated name", persistedLabel.Name);
        Assert.Equal("updated color", persistedLabel.Color);
    }

    private static string LabelsPath(Guid teamId)
    {
        return $"/api/teams/{teamId}/labels";
    }

    private static string LabelPath(Guid labelId)
    {
        return $"/api/labels/{labelId}";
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
