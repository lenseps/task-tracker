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

public sealed class CommentEndpointsTests : IDisposable
{
    private const string Password = "SecurePass123!";
    private readonly TestApplicationFactory _factory = new("Testing");

    public CommentEndpointsTests()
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
    public async Task TeamMemberCanCreateAndListCommentForTask()
    {
        var author = await CreateUserAsync("author@example.com", "author");
        var forgedAuthor = await CreateUserAsync("forged@example.com", "forged");
        var (task, _) = await CreateTaskForMembersAsync(author.Id);
        var (otherTask, _) = await CreateTaskForMembersAsync(forgedAuthor.Id);
        using var client = await CreateAuthenticatedClientAsync(author);

        using var createResponse = await client.PostAsJsonAsync(
            CommentsPath(task.Id),
            new
            {
                content = "Comment content",
                taskItemId = otherTask.Id,
                authorId = forgedAuthor.Id
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdComment = await createResponse.Content.ReadFromJsonAsync<CommentResponse>();
        Assert.NotNull(createdComment);
        Assert.Equal(task.Id, createdComment.TaskItemId);
        Assert.Equal(author.Id, createdComment.AuthorId);
        Assert.Equal("Comment content", createdComment.Content);
        Assert.Equal(
            $"/api/tasks/{task.Id}/comments/{createdComment.Id}",
            createResponse.Headers.Location?.OriginalString);

        using var listResponse = await client.GetAsync(CommentsPath(task.Id));

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var commentList = await listResponse.Content.ReadFromJsonAsync<CommentListResponse>();
        Assert.NotNull(commentList);
        Assert.Equal(createdComment, Assert.Single(commentList.Comments));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persistedComment = await context.Comments.SingleAsync(
            comment => comment.Id == createdComment.Id);
        Assert.Equal(task.Id, persistedComment.TaskItemId);
        Assert.Equal(author.Id, persistedComment.AuthorId);
        Assert.Equal("Comment content", persistedComment.Content);
    }

    [Fact]
    public async Task NonMemberCannotCreateOrListTaskComments()
    {
        var member = await CreateUserAsync("member@example.com", "member");
        var (task, _) = await CreateTaskForMembersAsync(member.Id);
        var nonMember = await CreateUserAsync("nonmember@example.com", "nonmember");
        using var client = await CreateAuthenticatedClientAsync(nonMember);

        using var createResponse = await client.PostAsJsonAsync(
            CommentsPath(task.Id),
            new { content = "Forbidden comment" });
        using var listResponse = await client.GetAsync(CommentsPath(task.Id));

        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Comments.ToListAsync());
    }

    [Fact]
    public async Task MissingTaskReturnsNotFoundForCreateAndList()
    {
        var user = await CreateUserAsync("user@example.com", "user");
        using var client = await CreateAuthenticatedClientAsync(user);
        var missingTaskId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            CommentsPath(missingTaskId),
            new { content = "Comment content" });
        using var listResponse = await client.GetAsync(CommentsPath(missingTaskId));

        Assert.Equal(HttpStatusCode.NotFound, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateAndListCommentsRequireAuthentication()
    {
        using var client = CreateClient();
        var taskId = Guid.NewGuid();

        using var createResponse = await client.PostAsJsonAsync(
            CommentsPath(taskId),
            new { content = "Comment content" });
        using var listResponse = await client.GetAsync(CommentsPath(taskId));

        Assert.Equal(HttpStatusCode.Unauthorized, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listResponse.StatusCode);
    }

    [Fact]
    public async Task CreateCommentRejectsEmptyAndOverlongContent()
    {
        var member = await CreateUserAsync("member@example.com", "member");
        var (task, _) = await CreateTaskForMembersAsync(member.Id);
        using var client = await CreateAuthenticatedClientAsync(member);

        using var emptyResponse = await client.PostAsJsonAsync(
            CommentsPath(task.Id),
            new { content = "" });
        using var overlongResponse = await client.PostAsJsonAsync(
            CommentsPath(task.Id),
            new { content = new string('x', 4001) });

        Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overlongResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Comments.ToListAsync());
    }

    [Fact]
    public async Task TeamMemberCanDeleteCommentButNonMembersCannot()
    {
        var author = await CreateUserAsync("author@example.com", "author");
        var teamMember = await CreateUserAsync("member@example.com", "member");
        var nonMember = await CreateUserAsync("nonmember@example.com", "nonmember");
        var (task, _) = await CreateTaskForMembersAsync(author.Id, teamMember.Id);
        using var authorClient = await CreateAuthenticatedClientAsync(author);
        using var memberClient = await CreateAuthenticatedClientAsync(teamMember);
        using var nonMemberClient = await CreateAuthenticatedClientAsync(nonMember);

        using var createResponse = await authorClient.PostAsJsonAsync(
            CommentsPath(task.Id),
            new { content = "Comment to delete" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var comment = await createResponse.Content.ReadFromJsonAsync<CommentResponse>();
        Assert.NotNull(comment);

        using var memberDelete = await memberClient.DeleteAsync(CommentPath(comment.Id));

        Assert.Equal(HttpStatusCode.NoContent, memberDelete.StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await context.Comments.AnyAsync(item => item.Id == comment.Id));
        }

        using var secondCreateResponse = await authorClient.PostAsJsonAsync(
            CommentsPath(task.Id),
            new { content = "Comment protected from non-members" });
        Assert.Equal(HttpStatusCode.Created, secondCreateResponse.StatusCode);
        var secondComment = await secondCreateResponse.Content.ReadFromJsonAsync<CommentResponse>();
        Assert.NotNull(secondComment);

        using var forbiddenDelete = await nonMemberClient.DeleteAsync(CommentPath(secondComment.Id));
        using var missingDelete = await memberClient.DeleteAsync(CommentPath(Guid.NewGuid()));
        using var anonymousClient = CreateClient();
        using var anonymousDelete = await anonymousClient.DeleteAsync(CommentPath(secondComment.Id));

        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousDelete.StatusCode);
    }

    private static string CommentsPath(Guid taskId)
    {
        return $"/api/tasks/{taskId}/comments";
    }

    private static string CommentPath(Guid commentId)
    {
        return $"/api/comments/{commentId}";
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

    private async Task<(TaskItem Task, Team Team)> CreateTaskForMembersAsync(params Guid[] memberIds)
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
        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            CreatedById = memberIds[0],
            Title = "Task",
            Description = "Task description",
            Status = TaskItemStatus.ToDo,
            Project = project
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
        context.Add(task);
        context.AddRange(memberships);
        await context.SaveChangesAsync();
        return (task, team);
    }
}
