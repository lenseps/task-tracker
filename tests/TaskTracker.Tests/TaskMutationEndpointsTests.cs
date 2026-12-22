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

public sealed class TaskMutationEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public TaskMutationEndpointsTests()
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
    public async Task OwnerCanUpdateTaskAndProtectedFieldsRemainUnchanged()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var assignee = await CreateUserAsync("assignee@example.com", "assignee");
        var forgedUser = await CreateUserAsync("forged@example.com", "forged");
        var (_, project, task) = await CreateTaskAsync(
            (owner.Id, TeamRole.Owner),
            (assignee.Id, TeamRole.Member));
        using var client = await CreateAuthenticatedClientAsync(owner);
        var dueDate = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.FromHours(3));

        TaskItem original;
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            original = await context.TaskItems.AsNoTracking().SingleAsync(item => item.Id == task.Id);
        }

        await Task.Delay(20);
        using var response = await client.PutAsJsonAsync(
            TaskPath(task.Id),
            new
            {
                title = "Updated task",
                description = "Updated description",
                status = "Review",
                assigneeId = assignee.Id,
                dueDate,
                projectId = Guid.NewGuid(),
                createdById = forgedUser.Id
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskResponse>();
        Assert.NotNull(updated);
        Assert.Equal("Updated task", updated.Title);
        Assert.Equal("Updated description", updated.Description);
        Assert.Equal(TaskItemStatus.InReview, updated.Status);
        Assert.Equal(assignee.Id, updated.AssigneeId);
        Assert.Equal(dueDate.ToUniversalTime(), updated.DueDate);
        Assert.Equal(project.Id, updated.ProjectId);
        Assert.Equal(owner.Id, updated.CreatedById);
        Assert.Equal(new DateTimeOffset(original.CreatedAt), updated.CreatedAt);
        Assert.True(updated.UpdatedAt > new DateTimeOffset(original.UpdatedAt));

        using var verificationScope = _factory.Services.CreateScope();
        var verificationContext = verificationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await verificationContext.TaskItems.SingleAsync(item => item.Id == task.Id);
        Assert.Equal(project.Id, persisted.ProjectId);
        Assert.Equal(owner.Id, persisted.CreatedById);
        Assert.Equal(original.CreatedAt, persisted.CreatedAt);
        Assert.Equal(TaskItemStatus.InReview, persisted.Status);
        Assert.Equal(assignee.Id, persisted.AssigneeId);
        Assert.Equal(dueDate.UtcDateTime, persisted.DueDate);
        Assert.True(persisted.UpdatedAt > original.UpdatedAt);
    }

    [Fact]
    public async Task MemberCanUpdateAndDeleteTaskAndClearNullableFields()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var (_, _, task) = await CreateTaskAsync(
            (owner.Id, TeamRole.Owner),
            (member.Id, TeamRole.Member));
        using var client = await CreateAuthenticatedClientAsync(member);

        using var updateResponse = await client.PutAsJsonAsync(
            TaskPath(task.Id),
            new
            {
                title = "Member update",
                description = "Changed by member",
                status = "Todo",
                assigneeId = (Guid?)null,
                dueDate = (DateTimeOffset?)null
            });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<TaskResponse>();
        Assert.NotNull(updated);
        Assert.Equal(TaskItemStatus.ToDo, updated.Status);
        Assert.Null(updated.AssigneeId);
        Assert.Null(updated.DueDate);

        using var deleteResponse = await client.DeleteAsync(TaskPath(task.Id));

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await context.TaskItems.AnyAsync(item => item.Id == task.Id));
    }

    [Fact]
    public async Task OwnerCanDeleteTask()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var (_, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var response = await client.DeleteAsync(TaskPath(task.Id));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await context.TaskItems.AnyAsync(item => item.Id == task.Id));
    }

    [Fact]
    public async Task AssigneeFromAnotherTeamIsRejectedWithoutChangingTask()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var externalUser = await CreateUserAsync("external@example.com", "external");
        var (_, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        await CreateTaskAsync((externalUser.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var response = await client.PutAsJsonAsync(
            TaskPath(task.Id),
            new
            {
                title = "Should not persist",
                description = "Invalid assignee",
                status = "InProgress",
                assigneeId = externalUser.Id,
                dueDate = (DateTimeOffset?)null
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await context.TaskItems.SingleAsync(item => item.Id == task.Id);
        Assert.Equal("Task", persisted.Title);
        Assert.Null(persisted.AssigneeId);
    }

    [Fact]
    public async Task NonMembersAreForbiddenAndMissingTasksReturnNotFound()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var outsider = await CreateUserAsync("outsider@example.com", "outsider");
        var (_, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        using var outsiderClient = await CreateAuthenticatedClientAsync(outsider);
        using var anonymousClient = CreateClient();
        var update = new
        {
            title = "Update",
            description = "Description",
            status = "Done",
            assigneeId = (Guid?)null,
            dueDate = (DateTimeOffset?)null
        };
        var missingTaskPath = TaskPath(Guid.NewGuid());

        using var forbiddenUpdate = await outsiderClient.PutAsJsonAsync(TaskPath(task.Id), update);
        using var forbiddenDelete = await outsiderClient.DeleteAsync(TaskPath(task.Id));
        using var missingUpdate = await outsiderClient.PutAsJsonAsync(missingTaskPath, update);
        using var missingDelete = await outsiderClient.DeleteAsync(missingTaskPath);
        using var anonymousUpdate = await anonymousClient.PutAsJsonAsync(missingTaskPath, update);
        using var anonymousDelete = await anonymousClient.DeleteAsync(missingTaskPath);

        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousDelete.StatusCode);
    }

    [Fact]
    public async Task UpdateTaskRejectsMissingRequiredFields()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var (_, _, task) = await CreateTaskAsync((owner.Id, TeamRole.Owner));
        using var client = await CreateAuthenticatedClientAsync(owner);

        using var response = await client.PutAsJsonAsync(TaskPath(task.Id), new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string TaskPath(Guid taskId) => $"/api/tasks/{taskId}";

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
            CreatedById = memberships.First(membership => membership.Role == TeamRole.Owner).UserId,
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
}
