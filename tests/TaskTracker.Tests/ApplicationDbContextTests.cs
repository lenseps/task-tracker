using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public class ApplicationDbContextTests
{
    [Fact]
    public void Context_UsesSqliteAndBuildsExpectedModel()
    {
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite("Data Source=:memory:"));

        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", context.Database.ProviderName);
        Assert.Equal(typeof(Guid), context.Model.FindEntityType(typeof(ApplicationUser))!
            .FindProperty(nameof(ApplicationUser.Id))!.ClrType);
        Assert.Equal(typeof(Guid), context.Model.FindEntityType(typeof(IdentityRole<Guid>))!
            .FindProperty(nameof(IdentityRole<Guid>.Id))!.ClrType);

        var teamMember = context.Model.FindEntityType(typeof(TeamMember))!;
        Assert.Contains(teamMember.GetIndexes(), index =>
            index.IsUnique &&
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(TeamMember.TeamId), nameof(TeamMember.UserId)]));
        Assert.Equal(DeleteBehavior.Cascade, teamMember.GetForeignKeys()
            .Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(ApplicationUser))
            .DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<TeamMember, Team>(context));
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<Project, Team>(context));
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<Label, Team>(context));
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<TaskItem, Project>(context));

        var taskItem = context.Model.FindEntityType(typeof(TaskItem))!;
        Assert.Equal(DeleteBehavior.SetNull, taskItem.GetForeignKeys()
            .Single(foreignKey => foreignKey.Properties.Single().Name == nameof(TaskItem.AssigneeId))
            .DeleteBehavior);
        var createdByForeignKey = taskItem.GetForeignKeys()
            .Single(foreignKey => foreignKey.Properties.Single().Name == nameof(TaskItem.CreatedById));
        Assert.Equal(typeof(ApplicationUser), createdByForeignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, createdByForeignKey.DeleteBehavior);
        Assert.False(createdByForeignKey.Properties.Single().IsNullable);
        Assert.True(taskItem.FindProperty(nameof(TaskItem.AssigneeId))!.IsNullable);
        Assert.True(taskItem.FindProperty(nameof(TaskItem.DueDate))!.IsNullable);
        Assert.False(taskItem.FindProperty(nameof(TaskItem.Title))!.IsNullable);
        Assert.Equal(200, taskItem.FindProperty(nameof(TaskItem.Title))!.GetMaxLength());

        var comment = context.Model.FindEntityType(typeof(Comment))!;
        Assert.Equal(DeleteBehavior.Restrict, comment.GetForeignKeys()
            .Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(ApplicationUser))
            .DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<Comment, TaskItem>(context));
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<TaskLabel, TaskItem>(context));
        Assert.Equal(DeleteBehavior.Cascade, GetDeleteBehavior<TaskLabel, Label>(context));

        var taskLabel = context.Model.FindEntityType(typeof(TaskLabel))!;
        Assert.Equal(
            [nameof(TaskLabel.TaskItemId), nameof(TaskLabel.LabelId)],
            taskLabel.FindPrimaryKey()!.Properties.Select(property => property.Name));

        context.Database.OpenConnection();
        context.Database.EnsureCreated();
    }

    [Fact]
    public async Task TaskItemCreationAndUpdatesSetUtcTimestamps()
    {
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite("Data Source=:memory:"));

        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Database.OpenConnection();
        await context.Database.MigrateAsync();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "creator",
            Email = "creator@example.com"
        };
        var team = new Team { Id = Guid.NewGuid(), Name = "Team", Description = "Team description" };
        var project = new Project
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Name = "Project",
            Description = "Project description"
        };
        context.AddRange(user, team, project);
        await context.SaveChangesAsync();

        var task = new TaskItem
        {
            ProjectId = project.Id,
            CreatedById = user.Id,
            Title = "Task",
            Description = "Task description"
        };
        context.TaskItems.Add(task);
        await context.SaveChangesAsync();

        var createdAt = task.CreatedAt;
        Assert.Equal(DateTimeKind.Utc, createdAt.Kind);
        Assert.Equal(createdAt, task.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, task.UpdatedAt.Kind);

        task.Title = "Updated task";
        task.UpdatedAt = DateTime.UnixEpoch;
        await context.SaveChangesAsync();

        Assert.Equal(createdAt, task.CreatedAt);
        Assert.True(task.UpdatedAt > createdAt);
        Assert.Equal(DateTimeKind.Utc, task.UpdatedAt.Kind);

        context.ChangeTracker.Clear();
        var persistedTask = await context.TaskItems.AsNoTracking()
            .SingleAsync(item => item.Id == task.Id);
        Assert.Equal(createdAt, persistedTask.CreatedAt);
        Assert.Equal(task.UpdatedAt, persistedTask.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, persistedTask.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, persistedTask.UpdatedAt.Kind);
    }

    [Fact]
    public void TaskItemCreationAndUpdatesSetUtcTimestampsSynchronously()
    {
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite("Data Source=:memory:"));

        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Database.OpenConnection();
        context.Database.Migrate();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "sync-creator",
            Email = "sync-creator@example.com"
        };
        var team = new Team { Id = Guid.NewGuid(), Name = "Sync team", Description = "Team description" };
        var project = new Project
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Name = "Sync project",
            Description = "Project description"
        };
        context.AddRange(user, team, project);
        context.SaveChanges();

        var task = new TaskItem
        {
            ProjectId = project.Id,
            CreatedById = user.Id,
            Title = "Sync task",
            Description = "Task description"
        };
        context.TaskItems.Add(task);
        context.SaveChanges();

        var createdAt = task.CreatedAt;
        Assert.Equal(DateTimeKind.Utc, createdAt.Kind);
        Assert.Equal(createdAt, task.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, task.UpdatedAt.Kind);

        task.Title = "Updated sync task";
        task.UpdatedAt = DateTime.UnixEpoch;
        context.SaveChanges();

        Assert.Equal(createdAt, task.CreatedAt);
        Assert.True(task.UpdatedAt > createdAt);
        Assert.Equal(DateTimeKind.Utc, task.UpdatedAt.Kind);

        context.ChangeTracker.Clear();
        var persistedTask = context.TaskItems.AsNoTracking()
            .Single(item => item.Id == task.Id);
        Assert.Equal(createdAt, persistedTask.CreatedAt);
        Assert.Equal(task.UpdatedAt, persistedTask.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, persistedTask.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, persistedTask.UpdatedAt.Kind);
    }

    [Fact]
    public async Task TaskAuditMigrationRejectsExistingTasksWithoutChangingThem()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261219233120_InitialCreate");

        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "AspNetUsers"
                ("Id", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES
                ({userId}, 0, 0, 0, 0, 0);
            """);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "Teams" ("Id", "Name", "Description", "CreatedAt")
            VALUES ({teamId}, {"Team"}, {"Description"}, {DateTime.UtcNow});
            """);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "Projects" ("Id", "TeamId", "Name", "Description", "CreatedAt")
            VALUES ({projectId}, {teamId}, {"Project"}, {"Description"}, {DateTime.UtcNow});
            """);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "TaskItems" ("Id", "ProjectId", "Title", "Description", "Status", "CreatedAt")
            VALUES ({taskId}, {projectId}, {"Task"}, {"Description"}, 0, {DateTime.UtcNow});
            """);

        var exception = await Assert.ThrowsAsync<SqliteException>(() => migrator.MigrateAsync());

        Assert.Contains("TaskItems must be empty", exception.Message, StringComparison.Ordinal);
        await using var command = connection.CreateCommand();
        command.CommandText = """SELECT COUNT(*) FROM "TaskItems";""";
        Assert.Equal(1L, (long)(await command.ExecuteScalarAsync())!);
        Assert.Equal(
            ["20261219233120_InitialCreate"],
            await context.Database.GetAppliedMigrationsAsync());
    }

    private static DeleteBehavior GetDeleteBehavior<TEntity, TPrincipal>(ApplicationDbContext context)
    {
        return context.Model.FindEntityType(typeof(TEntity))!.GetForeignKeys()
            .Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(TPrincipal))
            .DeleteBehavior;
    }
}
