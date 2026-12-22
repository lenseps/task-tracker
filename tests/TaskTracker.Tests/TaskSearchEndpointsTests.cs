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

public sealed class TaskSearchEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public TaskSearchEndpointsTests()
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
    public async Task SearchSupportsTitleProjectStatusAssigneeAndLabelFilters()
    {
        var scenario = await CreateScenarioAsync();
        using var client = await CreateAuthenticatedClientAsync(scenario.Owner);

        var titleMatches = await GetTasksAsync(client, Query(("search", "aLpHa")));
        AssertTaskIds(titleMatches, scenario.FirstTask.Id, scenario.SecondTask.Id, scenario.SecondProjectTask.Id);

        var projectMatches = await GetTasksAsync(client, Query(("projectId", scenario.Project.Id.ToString())));
        AssertTaskIds(
            projectMatches,
            scenario.FirstTask.Id,
            scenario.SecondTask.Id,
            scenario.ThirdTask.Id,
            scenario.FourthTask.Id);

        var todoMatches = await GetTasksAsync(client, Query(("status", "Todo")));
        AssertTaskIds(todoMatches, scenario.FirstTask.Id, scenario.SecondProjectTask.Id);
        var inProgressMatches = await GetTasksAsync(client, Query(("status", "InProgress")));
        AssertTaskIds(inProgressMatches, scenario.SecondTask.Id);
        var reviewMatches = await GetTasksAsync(client, Query(("status", "Review")));
        AssertTaskIds(reviewMatches, scenario.ThirdTask.Id);
        var doneMatches = await GetTasksAsync(client, Query(("status", "Done")));
        AssertTaskIds(doneMatches, scenario.FourthTask.Id);

        var assigneeMatches = await GetTasksAsync(
            client,
            Query(("assigneeId", scenario.Member.Id.ToString())));
        AssertTaskIds(assigneeMatches, scenario.FirstTask.Id, scenario.ThirdTask.Id, scenario.SecondProjectTask.Id);

        var labelMatches = await GetTasksAsync(
            client,
            Query(("labelId", scenario.WorkflowLabel.Id.ToString())));
        AssertTaskIds(labelMatches, scenario.FirstTask.Id, scenario.SecondTask.Id, scenario.SecondProjectTask.Id);
    }

    [Fact]
    public async Task DueDateRangeIncludesBoundariesAndExcludesTasksWithoutDueDates()
    {
        var scenario = await CreateScenarioAsync();
        using var client = await CreateAuthenticatedClientAsync(scenario.Owner);
        var matches = await GetTasksAsync(
            client,
            Query(
                ("dueDateFrom", "2030-01-10T00:00:00Z"),
                ("dueDateTo", "2030-01-20T00:00:00Z")));

        AssertTaskIds(
            matches,
            scenario.FirstTask.Id,
            scenario.SecondTask.Id,
            scenario.FourthTask.Id,
            scenario.SecondProjectTask.Id);
        Assert.DoesNotContain(matches.Tasks, task => task.Id == scenario.ThirdTask.Id);
    }

    [Fact]
    public async Task FiltersCombineWithAndAndEmptyFiltersReturnOnlyAccessibleTasks()
    {
        var scenario = await CreateScenarioAsync();
        using var client = await CreateAuthenticatedClientAsync(scenario.Owner);

        var allAccessible = await GetTasksAsync(client, string.Empty);
        AssertTaskIds(
            allAccessible,
            scenario.FirstTask.Id,
            scenario.SecondTask.Id,
            scenario.ThirdTask.Id,
            scenario.FourthTask.Id,
            scenario.SecondProjectTask.Id);
        Assert.DoesNotContain(allAccessible.Tasks, task => task.Id == scenario.ForeignTask.Id);

        var matchingAllFilters = await GetTasksAsync(
            client,
            Query(
                ("projectId", scenario.Project.Id.ToString()),
                ("status", "Todo"),
                ("assigneeId", scenario.Member.Id.ToString()),
                ("labelId", scenario.WorkflowLabel.Id.ToString()),
                ("dueDateFrom", "2030-01-10T00:00:00Z"),
                ("dueDateTo", "2030-01-10T00:00:00Z"),
                ("search", "ALPHA")));
        AssertTaskIds(matchingAllFilters, scenario.FirstTask.Id);

        using var foreignTeamClient = await CreateAuthenticatedClientAsync(scenario.ForeignOwner);
        var foreignTasks = await GetTasksAsync(foreignTeamClient, string.Empty);
        AssertTaskIds(foreignTasks, scenario.ForeignTask.Id);
    }

    [Fact]
    public async Task CrossTeamProjectAndLabelFiltersAreForbidden()
    {
        var scenario = await CreateScenarioAsync();
        using var client = await CreateAuthenticatedClientAsync(scenario.Owner);

        using var foreignProjectResponse = await client.GetAsync(
            SearchPath(Query(("projectId", scenario.ForeignProject.Id.ToString()))));
        using var foreignLabelResponse = await client.GetAsync(
            SearchPath(Query(("labelId", scenario.ForeignLabel.Id.ToString()))));

        Assert.Equal(HttpStatusCode.Forbidden, foreignProjectResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignLabelResponse.StatusCode);
        Assert.Empty(await foreignProjectResponse.Content.ReadAsStringAsync());
        Assert.Empty(await foreignLabelResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task InvalidStatusesAndMalformedQueryValuesAreRejected()
    {
        var scenario = await CreateScenarioAsync();
        using var client = await CreateAuthenticatedClientAsync(scenario.Owner);

        using var invalidStatus = await client.GetAsync(SearchPath(Query(("status", "Invalid"))));
        using var malformedDate = await client.GetAsync(SearchPath(Query(("dueDateFrom", "not-a-date"))));
        using var malformedGuid = await client.GetAsync(SearchPath(Query(("projectId", "not-a-guid"))));
        using var reversedRange = await client.GetAsync(SearchPath(Query(
            ("dueDateFrom", "2030-01-20T00:00:00Z"),
            ("dueDateTo", "2030-01-10T00:00:00Z"))));

        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedDate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedGuid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reversedRange.StatusCode);
    }

    [Fact]
    public async Task SearchRequiresAuthentication()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(SearchPath(string.Empty));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string SearchPath(string query)
    {
        return string.IsNullOrEmpty(query) ? "/api/tasks" : $"/api/tasks?{query}";
    }

    private static string Query(params (string Key, string Value)[] values)
    {
        return string.Join("&", values.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
    }

    private static async Task<TaskListResponse> GetTasksAsync(HttpClient client, string query)
    {
        using var response = await client.GetAsync(SearchPath(query));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<TaskListResponse>();
        Assert.NotNull(result);
        return result;
    }

    private static void AssertTaskIds(TaskListResponse response, params Guid[] expectedIds)
    {
        Assert.Equal(expectedIds.Order(), response.Tasks.Select(task => task.Id).Order());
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

    private async Task<TaskSearchScenario> CreateScenarioAsync()
    {
        var owner = await CreateUserAsync("owner@example.com", "owner");
        var member = await CreateUserAsync("member@example.com", "member");
        var foreignOwner = await CreateUserAsync("foreign@example.com", "foreign");
        var now = DateTime.UtcNow;

        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Main team",
            Description = "Main team",
            CreatedAt = now
        };
        var foreignTeam = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Foreign team",
            Description = "Foreign team",
            CreatedAt = now
        };
        var project = CreateProject(team, "Main project");
        var secondProject = CreateProject(team, "Second project");
        var foreignProject = CreateProject(foreignTeam, "Foreign project");
        var workflowLabel = CreateLabel(team, "workflow");
        var qaLabel = CreateLabel(team, "qa");
        var foreignLabel = CreateLabel(foreignTeam, "foreign label");

        var firstTask = CreateTask(
            project,
            owner.Id,
            "Alpha kickoff",
            TaskItemStatus.ToDo,
            member.Id,
            new DateTime(2030, 1, 10, 0, 0, 0, DateTimeKind.Utc));
        var secondTask = CreateTask(
            project,
            owner.Id,
            "ALPHA review prep",
            TaskItemStatus.InProgress,
            owner.Id,
            new DateTime(2030, 1, 20, 0, 0, 0, DateTimeKind.Utc));
        var thirdTask = CreateTask(
            project,
            owner.Id,
            "Beta code review",
            TaskItemStatus.InReview,
            member.Id,
            dueDate: null);
        var fourthTask = CreateTask(
            project,
            owner.Id,
            "Release done",
            TaskItemStatus.Done,
            assigneeId: null,
            new DateTime(2030, 1, 15, 0, 0, 0, DateTimeKind.Utc));
        var secondProjectTask = CreateTask(
            secondProject,
            owner.Id,
            "Alpha planning",
            TaskItemStatus.ToDo,
            member.Id,
            new DateTime(2030, 1, 10, 0, 0, 0, DateTimeKind.Utc));
        var foreignTask = CreateTask(
            foreignProject,
            foreignOwner.Id,
            "Alpha secret",
            TaskItemStatus.ToDo,
            foreignOwner.Id,
            new DateTime(2030, 1, 10, 0, 0, 0, DateTimeKind.Utc));

        var taskLabels = new[]
        {
            new TaskLabel { TaskItem = firstTask, Label = workflowLabel },
            new TaskLabel { TaskItem = secondTask, Label = workflowLabel },
            new TaskLabel { TaskItem = thirdTask, Label = qaLabel },
            new TaskLabel { TaskItem = fourthTask, Label = qaLabel },
            new TaskLabel { TaskItem = secondProjectTask, Label = workflowLabel },
            new TaskLabel { TaskItem = foreignTask, Label = foreignLabel }
        };
        var memberships = new[]
        {
            new TeamMember
            {
                Id = Guid.NewGuid(),
                Team = team,
                UserId = owner.Id,
                Role = TeamRole.Owner,
                JoinedAt = now
            },
            new TeamMember
            {
                Id = Guid.NewGuid(),
                Team = team,
                UserId = member.Id,
                Role = TeamRole.Member,
                JoinedAt = now
            },
            new TeamMember
            {
                Id = Guid.NewGuid(),
                Team = foreignTeam,
                UserId = foreignOwner.Id,
                Role = TeamRole.Owner,
                JoinedAt = now
            }
        };

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AddRange(team, foreignTeam);
        context.AddRange(project, secondProject, foreignProject);
        context.AddRange(workflowLabel, qaLabel, foreignLabel);
        context.AddRange(
            firstTask,
            secondTask,
            thirdTask,
            fourthTask,
            secondProjectTask,
            foreignTask);
        context.AddRange(taskLabels);
        context.AddRange(memberships);
        await context.SaveChangesAsync();

        return new TaskSearchScenario(
            owner,
            member,
            foreignOwner,
            project,
            secondProject,
            foreignProject,
            workflowLabel,
            foreignLabel,
            firstTask,
            secondTask,
            thirdTask,
            fourthTask,
            secondProjectTask,
            foreignTask);
    }

    private static Project CreateProject(Team team, string name)
    {
        return new Project
        {
            Id = Guid.NewGuid(),
            Team = team,
            TeamId = team.Id,
            Name = name,
            Description = name,
            CreatedAt = DateTime.UtcNow
        };
    }

    private static Label CreateLabel(Team team, string name)
    {
        return new Label
        {
            Id = Guid.NewGuid(),
            Team = team,
            TeamId = team.Id,
            Name = name,
            Color = "gray"
        };
    }

    private static TaskItem CreateTask(
        Project project,
        Guid creatorId,
        string title,
        TaskItemStatus status,
        Guid? assigneeId,
        DateTime? dueDate)
    {
        return new TaskItem
        {
            Id = Guid.NewGuid(),
            Project = project,
            ProjectId = project.Id,
            CreatedById = creatorId,
            Title = title,
            Description = title,
            Status = status,
            AssigneeId = assigneeId,
            DueDate = dueDate
        };
    }

    private sealed record TaskSearchScenario(
        ApplicationUser Owner,
        ApplicationUser Member,
        ApplicationUser ForeignOwner,
        Project Project,
        Project SecondProject,
        Project ForeignProject,
        Label WorkflowLabel,
        Label ForeignLabel,
        TaskItem FirstTask,
        TaskItem SecondTask,
        TaskItem ThirdTask,
        TaskItem FourthTask,
        TaskItem SecondProjectTask,
        TaskItem ForeignTask);
}
