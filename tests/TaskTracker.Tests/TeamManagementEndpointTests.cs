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

public sealed class TeamManagementEndpointTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public TeamManagementEndpointTests()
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
    public async Task UserListsOnlyTeamsTheyBelongToAndTheirRoles()
    {
        var user = await CreateUserAsync("user@example.com", "user");
        var otherOwner = await CreateUserAsync("owner@example.com", "owner");
        var firstTeam = await CreateTeamAsync((user.Id, TeamRole.Owner));
        var secondTeam = await CreateTeamAsync((otherOwner.Id, TeamRole.Owner), (user.Id, TeamRole.Member));
        await CreateTeamAsync((otherOwner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(user);

        using var response = await client.GetAsync("/api/teams");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var teamList = await response.Content.ReadFromJsonAsync<TeamListResponse>();
        Assert.NotNull(teamList);
        Assert.Equal(2, teamList.Teams.Count);
        Assert.Contains(teamList.Teams, team => team.Id == firstTeam.Id && team.Role == TeamRole.Owner);
        Assert.Contains(teamList.Teams, team => team.Id == secondTeam.Id && team.Role == TeamRole.Member);
    }

    [Fact]
    public async Task MembersCanViewTeamAndMemberListButNonMembersCannot()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var nonMember = await CreateUserAsync("outside@example.com", "outside");
        var team = await CreateTeamAsync((owner.Id, TeamRole.Owner), (member.Id, TeamRole.Member));
        using var ownerClient = await CreateAuthenticatedClientAsync(owner);
        using var memberClient = await CreateAuthenticatedClientAsync(member);
        using var outsiderClient = await CreateAuthenticatedClientAsync(nonMember);

        using var teamResponse = await memberClient.GetAsync($"/api/teams/{team.Id}");
        using var ownerMembersResponse = await ownerClient.GetAsync($"/api/teams/{team.Id}/members");
        using var memberMembersResponse = await memberClient.GetAsync($"/api/teams/{team.Id}/members");
        using var outsiderTeamResponse = await outsiderClient.GetAsync($"/api/teams/{team.Id}");
        using var outsiderMembersResponse = await outsiderClient.GetAsync($"/api/teams/{team.Id}/members");
        using var missingTeamResponse = await ownerClient.GetAsync($"/api/teams/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, teamResponse.StatusCode);
        var details = await teamResponse.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(details);
        Assert.Equal(team.Id, details.Id);
        Assert.Equal(HttpStatusCode.OK, ownerMembersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, memberMembersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderTeamResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderMembersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingTeamResponse.StatusCode);

        var members = await memberMembersResponse.Content.ReadFromJsonAsync<TeamMemberListResponse>();
        Assert.NotNull(members);
        Assert.Equal(2, members.Members.Count);
        Assert.Contains(members.Members, item =>
            item.UserId == owner.Id && item.Role == TeamRole.Owner);
        Assert.Contains(members.Members, item =>
            item.UserId == member.Id && item.Role == TeamRole.Member);

        var json = await memberMembersResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("normalizedEmail", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OwnerCanAddRegisteredUserAsMemberAndDuplicateAdditionConflicts()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var newMember = await CreateUserAsync("newmember@example.com", "newmember");
        var team = await CreateTeamAsync((owner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var addResponse = await client.PostAsJsonAsync(
            MembersPath(team.Id),
            new AddTeamMemberRequest { Email = newMember.Email! });

        Assert.Equal(HttpStatusCode.Created, addResponse.StatusCode);
        var addedMember = await addResponse.Content.ReadFromJsonAsync<TeamMemberResponse>();
        Assert.NotNull(addedMember);
        Assert.Equal(newMember.Id, addedMember.UserId);
        Assert.Equal(newMember.Email, addedMember.Email);
        Assert.Equal(TeamRole.Member, addedMember.Role);
        Assert.Equal($"/api/teams/{team.Id}/members/{newMember.Id}", addResponse.Headers.Location?.OriginalString);

        using var duplicateResponse = await client.PostAsJsonAsync(
            MembersPath(team.Id),
            new AddTeamMemberRequest { Email = newMember.Email! });
        using var unknownUserResponse = await client.PostAsJsonAsync(
            MembersPath(team.Id),
            new AddTeamMemberRequest { Email = "unknown@example.com" });

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownUserResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var membership = await context.TeamMembers.SingleAsync(
            item => item.TeamId == team.Id && item.UserId == newMember.Id);
        Assert.Equal(TeamRole.Member, membership.Role);
    }

    [Fact]
    public async Task MemberCannotAddOrRemoveUsersOrManageAnotherTeam()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var target = await CreateUserAsync("target@example.com", "target");
        var otherOwner = await CreateUserAsync("otherowner@example.com", "otherowner");
        var team = await CreateTeamAsync((owner.Id, TeamRole.Owner), (member.Id, TeamRole.Member));
        var otherTeam = await CreateTeamAsync((otherOwner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(member);

        using var addResponse = await client.PostAsJsonAsync(
            MembersPath(team.Id),
            new AddTeamMemberRequest { Email = target.Email! });
        using var removeResponse = await client.DeleteAsync(MemberPath(team.Id, owner.Id));
        using var crossTeamAddResponse = await client.PostAsJsonAsync(
            MembersPath(otherTeam.Id),
            new AddTeamMemberRequest { Email = target.Email! });
        using var crossTeamRemoveResponse = await client.DeleteAsync(MemberPath(otherTeam.Id, otherOwner.Id));

        Assert.Equal(HttpStatusCode.Forbidden, addResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, removeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crossTeamAddResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crossTeamRemoveResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await context.TeamMembers.AnyAsync(
            item => item.TeamId == team.Id && item.UserId == target.Id));
        Assert.True(await context.TeamMembers.AnyAsync(
            item => item.TeamId == otherTeam.Id && item.UserId == otherOwner.Id));
    }

    [Fact]
    public async Task OwnerCanRemoveMemberButCannotRemoveNonMember()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var outsider = await CreateUserAsync("outsider@example.com", "outsider");
        var team = await CreateTeamAsync((owner.Id, TeamRole.Owner), (member.Id, TeamRole.Member));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var removeResponse = await client.DeleteAsync(MemberPath(team.Id, member.Id));
        using var missingMemberResponse = await client.DeleteAsync(MemberPath(team.Id, outsider.Id));

        Assert.Equal(HttpStatusCode.NoContent, removeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingMemberResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await context.TeamMembers.AnyAsync(
            item => item.TeamId == team.Id && item.UserId == member.Id));
        Assert.True(await context.TeamMembers.AnyAsync(
            item => item.TeamId == team.Id && item.UserId == owner.Id));
    }

    [Fact]
    public async Task OwnerCannotRemoveTheLastOwner()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var team = await CreateTeamAsync((owner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var response = await client.DeleteAsync(MemberPath(team.Id, owner.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await context.TeamMembers.AnyAsync(
            item => item.TeamId == team.Id && item.UserId == owner.Id));
    }

    [Fact]
    public async Task TeamManagementEndpointsRequireAuthentication()
    {
        using var client = CreateClient();
        var teamId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        using var teamsResponse = await client.GetAsync("/api/teams");
        using var detailsResponse = await client.GetAsync($"/api/teams/{teamId}");
        using var membersResponse = await client.GetAsync(MembersPath(teamId));
        using var addResponse = await client.PostAsJsonAsync(
            MembersPath(teamId),
            new AddTeamMemberRequest { Email = "user@example.com" });
        using var removeResponse = await client.DeleteAsync(MemberPath(teamId, userId));

        Assert.Equal(HttpStatusCode.Unauthorized, teamsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detailsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, membersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, addResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, removeResponse.StatusCode);
    }

    private static string MembersPath(Guid teamId)
    {
        return $"/api/teams/{teamId}/members";
    }

    private static string MemberPath(Guid teamId, Guid userId)
    {
        return $"{MembersPath(teamId)}/{userId}";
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

    private async Task<Team> CreateTeamAsync(params (Guid UserId, TeamRole Role)[] memberships)
    {
        var createdAt = DateTime.UtcNow;
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = $"Team {Guid.NewGuid():N}",
            Description = "Team description",
            CreatedAt = createdAt
        };
        var teamMembers = memberships.Select(membership => new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = membership.UserId,
            Role = membership.Role,
            JoinedAt = createdAt,
            Team = team
        });

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Add(team);
        context.AddRange(teamMembers);
        await context.SaveChangesAsync();
        return team;
    }
}
