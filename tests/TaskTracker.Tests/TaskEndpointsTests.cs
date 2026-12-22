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

public sealed class TaskEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public TaskEndpointsTests()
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
    public async Task TeamMemberCanCreateAndListTaskForProject()
    {
        var creator = await CreateUserAsync("creator@example.com", "creator");
        var assignee = await CreateUserAsync("assignee@example.com", "assignee");
        var forgedCreator = await CreateUserAsync("forged@example.com", "forged");
        var (team, project) = await CreateProjectForMembersAsync(creator.Id, assignee.Id);
        using var client = await CreateAuthenticatedClientAsync(creator);
        var dueDate = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.FromHours(3));

        using var createResponse = await client.PostAsJsonAsync(
            TasksPath(project.Id),
            new
            {
                title = "Task",
                description = "Task description",
                projectId = Guid.NewGuid(),
                createdById = forgedCreator.Id,
                assigneeId = assignee.Id,
                status = "InProgress",
                dueDate
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdTask = await createResponse.Content.ReadFromJsonAsync<TaskResponse>();
        Assert.NotNull(createdTask);
        Assert.Equal(project.Id, createdTask.ProjectId);
        Assert.Equal(creator.Id, createdTask.CreatedById);
        Assert.Equal(assignee.Id, createdTask.AssigneeId);
        Assert.Equal(TaskItemStatus.InProgress, createdTask.Status);
        Assert.Equal(dueDate.ToUniversalTime(), createdTask.DueDate);
        Assert.Equal("Task", createdTask.Title);
        Assert.Equal("Task description", createdTask.Description);
        Assert.Equal(
            $"/api/projects/{project.Id}/tasks/{createdTask.Id}",
            createResponse.Headers.Location?.OriginalString);

        using var listResponse = await client.GetAsync(TasksPath(project.Id));

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var taskList = await listResponse.Content.ReadFromJsonAsync<TaskListResponse>();
        Assert.NotNull(taskList);
        Assert.Equal(createdTask, Assert.Single(taskList.Tasks));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persistedTask = await context.TaskItems
            .Include(task => task.Project)
            .SingleAsync(task => task.Id == createdTask.Id);
        Assert.Equal(project.Id, persistedTask.ProjectId);
        Assert.Equal(creator.Id, persistedTask.CreatedById);
        Assert.Equal(assignee.Id, persistedTask.AssigneeId);
        Assert.Equal(TaskItemStatus.InProgress, persistedTask.Status);
        Assert.Equal(dueDate.UtcDateTime, persistedTask.DueDate);
        Assert.Equal(team.Id, persistedTask.Project.TeamId);
    }

    [Fact]
    public async Task NonMemberCannotCreateOrListProjectTasks()
    {
        var member = await CreateUserAsync("member@example.com", "member");
        var (_, project) = await CreateProjectForMembersAsync(member.Id);
        var nonMember = await CreateUserAsync("nonmember@example.com", "nonmember");
        using var client = await CreateAuthenticatedClientAsync(nonMember);

        using var createResponse = await client.PostAsJsonAsync(
            TasksPath(project.Id),
            new { title = "Forbidden", description = "Should not be saved" });
        using var listResponse = await client.GetAsync(TasksPath(project.Id));

        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.TaskItems.ToListAsync());
    }

    [Fact]
    public async Task AssigneeOutsideProjectTeamIsRejected()
    {
        var creator = await CreateUserAsync("creator@example.com", "creator");
        var externalAssignee = await CreateUserAsync("external@example.com", "external");
        var (_, project) = await CreateProjectForMembersAsync(creator.Id);
        await CreateProjectForMembersAsync(externalAssignee.Id);
        using var client = await CreateAuthenticatedClientAsync(creator);

        using var response = await client.PostAsJsonAsync(
            TasksPath(project.Id),
            new
            {
                title = "Task",
                description = "Task description",
                assigneeId = externalAssignee.Id
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.TaskItems.ToListAsync());
    }

    [Fact]
    public async Task MissingProjectReturnsNotFoundForCreateAndList()
    {
        var user = await CreateUserAsync("user@example.com", "user");
        using var client = await CreateAuthenticatedClientAsync(user);
        var missingProjectId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            TasksPath(missingProjectId),
            new { title = "Task", description = "Task description" });
        using var listResponse = await client.GetAsync(TasksPath(missingProjectId));

        Assert.Equal(HttpStatusCode.NotFound, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateAndListTasksRequireAuthentication()
    {
        using var client = CreateClient();
        var projectId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            TasksPath(projectId),
            new { title = "Task", description = "Task description" });
        using var listResponse = await client.GetAsync(TasksPath(projectId));

        Assert.Equal(HttpStatusCode.Unauthorized, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateTaskRejectsInvalidStatusAndMissingFields()
    {
        var user = await CreateUserAsync("member@example.com", "member");
        var (_, project) = await CreateProjectForMembersAsync(user.Id);
        using var client = await CreateAuthenticatedClientAsync(user);

        using var missingFieldsResponse = await client.PostAsJsonAsync(
            TasksPath(project.Id),
            new { });
        using var invalidStatusResponse = await client.PostAsJsonAsync(
            TasksPath(project.Id),
            new
            {
                title = "Task",
                description = "Task description",
                status = "NotAStatus"
            });

        Assert.Equal(HttpStatusCode.BadRequest, missingFieldsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatusResponse.StatusCode);
    }

    private static string TasksPath(Guid projectId)
    {
        return $"/api/projects/{projectId}/tasks";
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

    private async Task<(Team Team, Project Project)> CreateProjectForMembersAsync(params Guid[] memberIds)
    {
        var createdAt = DateTime.UtcNow;
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Team",
            Description = "Team description",
            CreatedAt = createdAt
        };
        var project = new Project
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Name = "Project",
            Description = "Project description",
            CreatedAt = createdAt,
            Team = team
        };
        var memberships = memberIds.Select(userId => new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = userId,
            Role = TeamRole.Member,
            JoinedAt = createdAt,
            Team = team
        });

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Add(team);
        context.Add(project);
        context.AddRange(memberships);
        await context.SaveChangesAsync();
        return (team, project);
    }
}
