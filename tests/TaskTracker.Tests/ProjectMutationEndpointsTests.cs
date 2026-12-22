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
using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;

namespace TaskTracker.Tests;

public sealed class ProjectMutationEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public ProjectMutationEndpointsTests()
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
    public async Task OwnerCanUpdateProjectWithoutChangingItsTeam()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var (team, project) = await CreateProjectAsync((owner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var response = await client.PutAsJsonAsync(
            ProjectPath(project.Id),
            new { name = "Updated project", description = "Updated description" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(updated);
        Assert.Equal(project.Id, updated.Id);
        Assert.Equal(team.Id, updated.TeamId);
        Assert.Equal("Updated project", updated.Name);
        Assert.Equal("Updated description", updated.Description);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await context.Projects.SingleAsync(item => item.Id == project.Id);
        Assert.Equal(team.Id, persisted.TeamId);
        Assert.Equal("Updated project", persisted.Name);
        Assert.Equal("Updated description", persisted.Description);
    }

    [Fact]
    public async Task OwnerCanDeleteProjectAndCascadeTaskData()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var (team, project) = await CreateProjectAsync((owner.Id, TeamRole.Owner));
        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            Title = "Task",
            Description = "Task description",
            CreatedById = owner.Id,
            Status = TaskItemStatus.ToDo
        };
        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            TaskItemId = task.Id,
            AuthorId = owner.Id,
            Content = "Comment",
            CreatedAt = DateTime.UtcNow
        };
        var label = new Label
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Name = "Label",
            Color = "blue"
        };
        var taskLabel = new TaskLabel { TaskItemId = task.Id, LabelId = label.Id };

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AddRange(task, comment, label, taskLabel);
            await context.SaveChangesAsync();
        }

        using var client = await CreateAuthenticatedClientAsync(owner);
        using var response = await client.DeleteAsync(ProjectPath(project.Id));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var verificationScope = _factory.Services.CreateScope();
        var verificationContext = verificationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await verificationContext.Projects.AnyAsync(item => item.Id == project.Id));
        Assert.False(await verificationContext.TaskItems.AnyAsync(item => item.Id == task.Id));
        Assert.False(await verificationContext.Comments.AnyAsync(item => item.Id == comment.Id));
        Assert.False(await verificationContext.TaskLabels.AnyAsync(item =>
            item.TaskItemId == task.Id && item.LabelId == label.Id));
        Assert.True(await verificationContext.Labels.AnyAsync(item => item.Id == label.Id));
    }

    [Fact]
    public async Task MembersAndNonMembersCannotUpdateOrDeleteProjects()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var outsider = await CreateUserAsync("outsider@example.com", "outsider");
        var (_, project) = await CreateProjectAsync(
            (owner.Id, TeamRole.Owner),
            (member.Id, TeamRole.Member));
        using var memberClient = await CreateAuthenticatedClientAsync(member);
        using var outsiderClient = await CreateAuthenticatedClientAsync(outsider);
        var update = new { name = "Not allowed", description = "Not allowed" };

        using var memberUpdate = await memberClient.PutAsJsonAsync(ProjectPath(project.Id), update);
        using var memberDelete = await memberClient.DeleteAsync(ProjectPath(project.Id));
        using var outsiderUpdate = await outsiderClient.PutAsJsonAsync(ProjectPath(project.Id), update);
        using var outsiderDelete = await outsiderClient.DeleteAsync(ProjectPath(project.Id));

        Assert.Equal(HttpStatusCode.Forbidden, memberUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderDelete.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unchanged = await context.Projects.SingleAsync(item => item.Id == project.Id);
        Assert.Equal("Project", unchanged.Name);
    }

    [Fact]
    public async Task MissingProjectReturnsNotFoundAndUnauthenticatedRequestsAreRejected()
    {
        var user = await CreateUserAsync("user@example.com", "user");
        using var authenticatedClient = await CreateAuthenticatedClientAsync(user);
        using var anonymousClient = CreateClient();
        var missingProjectId = Guid.NewGuid();

        using var missingUpdate = await authenticatedClient.PutAsJsonAsync(
            ProjectPath(missingProjectId),
            new { name = "Updated", description = "Updated" });
        using var missingDelete = await authenticatedClient.DeleteAsync(ProjectPath(missingProjectId));
        using var anonymousUpdate = await anonymousClient.PutAsJsonAsync(
            ProjectPath(missingProjectId),
            new { name = "Updated", description = "Updated" });
        using var anonymousDelete = await anonymousClient.DeleteAsync(ProjectPath(missingProjectId));

        Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousDelete.StatusCode);
    }

    [Fact]
    public async Task UpdateProjectRejectsMissingRequiredFields()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var (_, project) = await CreateProjectAsync((owner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var response = await client.PutAsJsonAsync(ProjectPath(project.Id), new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string ProjectPath(Guid projectId) => $"/api/projects/{projectId}";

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

    private async Task<(Team Team, Project Project)> CreateProjectAsync(
        params (Guid UserId, TeamRole Role)[] memberships)
    {
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Team",
            Description = "Team description",
            CreatedAt = DateTime.UtcNow
        };
        var project = new Project
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Name = "Project",
            Description = "Project description",
            CreatedAt = DateTime.UtcNow
        };
        var teamMembers = memberships.Select(membership => new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = membership.UserId,
            Role = membership.Role,
            JoinedAt = DateTime.UtcNow
        });

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AddRange(team, project);
        context.AddRange(teamMembers);
        await context.SaveChangesAsync();
        return (team, project);
    }
}
