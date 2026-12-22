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

public sealed class TaskLabelEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public TaskLabelEndpointsTests()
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
    public async Task OwnersAndMembersCanAssignListAndRemoveLabels()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var (team, _, task) = await CreateTaskAsync(
            (owner.Id, TeamRole.Owner),
            (member.Id, TeamRole.Member));
        var firstLabel = await CreateLabelAsync(team.Id, "first", "red");
        var secondLabel = await CreateLabelAsync(team.Id, "second", "blue");
        using var ownerClient = await CreateAuthenticatedClientAsync(owner);
        using var memberClient = await CreateAuthenticatedClientAsync(member);

        using var ownerAssignment = await ownerClient.PostAsync(
            TaskLabelPath(task.Id, firstLabel.Id),
            content: null);
        Assert.Equal(HttpStatusCode.Created, ownerAssignment.StatusCode);
        var assignedLabel = await ownerAssignment.Content.ReadFromJsonAsync<LabelResponse>();
        Assert.NotNull(assignedLabel);
        Assert.Equal(firstLabel.Id, assignedLabel.Id);
        Assert.Equal($"/api/tasks/{task.Id}/labels/{firstLabel.Id}",
            ownerAssignment.Headers.Location?.OriginalString);

        using var duplicateAssignment = await ownerClient.PostAsync(
            TaskLabelPath(task.Id, firstLabel.Id),
            content: null);
        using var memberAssignment = await memberClient.PostAsync(
            TaskLabelPath(task.Id, secondLabel.Id),
            content: null);
        using var listResponse = await memberClient.GetAsync(TaskLabelsPath(task.Id));

        Assert.Equal(HttpStatusCode.Conflict, duplicateAssignment.StatusCode);
        Assert.Equal(HttpStatusCode.Created, memberAssignment.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listedLabels = await listResponse.Content.ReadFromJsonAsync<LabelListResponse>();
        Assert.NotNull(listedLabels);
        Assert.Equal(
            new[] { firstLabel.Id, secondLabel.Id }.Order(),
            listedLabels.Labels.Select(label => label.Id).Order());

        using var memberRemoval = await memberClient.DeleteAsync(TaskLabelPath(task.Id, secondLabel.Id));
        Assert.Equal(HttpStatusCode.NoContent, memberRemoval.StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.True(await context.Labels.AnyAsync(label => label.Id == secondLabel.Id));
            Assert.False(await context.TaskLabels.AnyAsync(association =>
                association.TaskItemId == task.Id && association.LabelId == secondLabel.Id));
        }

        using var ownerRemoval = await ownerClient.DeleteAsync(TaskLabelPath(task.Id, firstLabel.Id));
        using var finalListResponse = await ownerClient.GetAsync(TaskLabelsPath(task.Id));
        Assert.Equal(HttpStatusCode.NoContent, ownerRemoval.StatusCode);
        Assert.Equal(HttpStatusCode.OK, finalListResponse.StatusCode);
        var remainingLabels = await finalListResponse.Content.ReadFromJsonAsync<LabelListResponse>();
        Assert.NotNull(remainingLabels);
        Assert.Empty(remainingLabels.Labels);

        using var verificationScope = _factory.Services.CreateScope();
        var verificationContext = verificationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await verificationContext.Labels.AnyAsync(label => label.Id == firstLabel.Id));
        Assert.True(await verificationContext.Labels.AnyAsync(label => label.Id == secondLabel.Id));
        Assert.Empty(await verificationContext.TaskLabels.ToListAsync());
    }

    [Fact]
    public async Task LabelsFromOtherTeamsAndUnassignedLabelsCannotBeRemoved()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var otherOwner = await CreateUserAsync("other@example.com", "other");
        var (team, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        var sameTeamLabel = await CreateLabelAsync(team.Id, "same team", "green");
        var (otherTeam, _, _) = await CreateTaskAsync((otherOwner.Id, TeamRole.Owner));
        var foreignLabel = await CreateLabelAsync(otherTeam.Id, "foreign", "purple");
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var crossTeamAssignment = await client.PostAsync(
            TaskLabelPath(task.Id, foreignLabel.Id),
            content: null);
        using var unassignedRemoval = await client.DeleteAsync(
            TaskLabelPath(task.Id, sameTeamLabel.Id));

        Assert.Equal(HttpStatusCode.NotFound, crossTeamAssignment.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unassignedRemoval.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.TaskLabels.ToListAsync());
        Assert.True(await context.Labels.AnyAsync(label => label.Id == sameTeamLabel.Id));
        Assert.True(await context.Labels.AnyAsync(label => label.Id == foreignLabel.Id));
    }

    [Fact]
    public async Task NonMembersCannotAccessTaskLabels()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var outsider = await CreateUserAsync("outsider@example.com", "outsider");
        var (team, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        var label = await CreateLabelAsync(team.Id, "label", "black");
        using var client = await CreateAuthenticatedClientAsync(outsider);

        using var assignment = await client.PostAsync(TaskLabelPath(task.Id, label.Id), content: null);
        using var removal = await client.DeleteAsync(TaskLabelPath(task.Id, label.Id));
        using var listing = await client.GetAsync(TaskLabelsPath(task.Id));

        Assert.Equal(HttpStatusCode.Forbidden, assignment.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, removal.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listing.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.TaskLabels.ToListAsync());
    }

    [Fact]
    public async Task MissingTasksReturnNotFoundAndOperationsRequireAuthentication()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var (team, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        var label = await CreateLabelAsync(team.Id, "label", "black");
        using var authenticatedClient = await CreateAuthenticatedClientAsync(owner);
        using var anonymousClient = CreateClient();
        var missingTaskId = Guid.NewGuid();

        using var missingAssignment = await authenticatedClient.PostAsync(
            TaskLabelPath(missingTaskId, label.Id),
            content: null);
        using var missingListing = await authenticatedClient.GetAsync(TaskLabelsPath(missingTaskId));
        using var missingRemoval = await authenticatedClient.DeleteAsync(
            TaskLabelPath(missingTaskId, label.Id));
        using var anonymousAssignment = await anonymousClient.PostAsync(
            TaskLabelPath(task.Id, label.Id),
            content: null);
        using var anonymousListing = await anonymousClient.GetAsync(TaskLabelsPath(task.Id));
        using var anonymousRemoval = await anonymousClient.DeleteAsync(TaskLabelPath(task.Id, label.Id));

        Assert.Equal(HttpStatusCode.NotFound, missingAssignment.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingListing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingRemoval.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAssignment.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousListing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRemoval.StatusCode);
    }

    private static string TaskLabelsPath(Guid taskId) => $"/api/tasks/{taskId}/labels";

    private static string TaskLabelPath(Guid taskId, Guid labelId)
    {
        return $"{TaskLabelsPath(taskId)}/{labelId}";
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

    private async Task<(Team Team, Project Project, TaskItem Task)> CreateTaskAsync(
        params (Guid UserId, TeamRole Role)[] memberships)
    {
        var now = DateTime.UtcNow;
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Team",
            Description = "Team description",
            CreatedAt = now
        };
        var project = new Project
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Name = "Project",
            Description = "Project description",
            CreatedAt = now,
            Team = team
        };
        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            Title = "Task",
            Description = "Task description",
            CreatedById = memberships.First(item => item.Role == TeamRole.Owner).UserId,
            Status = TaskItemStatus.ToDo,
            Project = project
        };
        var teamMembers = memberships.Select(membership => new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = membership.UserId,
            Role = membership.Role,
            JoinedAt = now,
            Team = team
        });

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AddRange(team, project, task);
        context.AddRange(teamMembers);
        await context.SaveChangesAsync();
        return (team, project, task);
    }

    private async Task<Label> CreateLabelAsync(Guid teamId, string name, string color)
    {
        var label = new Label
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Name = name,
            Color = color
        };
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Labels.Add(label);
        await context.SaveChangesAsync();
        return label;
    }
}
