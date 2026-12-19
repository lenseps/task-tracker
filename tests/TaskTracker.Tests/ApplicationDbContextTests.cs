using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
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
            .Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(ApplicationUser))
            .DeleteBehavior);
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

    private static DeleteBehavior GetDeleteBehavior<TEntity, TPrincipal>(ApplicationDbContext context)
    {
        return context.Model.FindEntityType(typeof(TEntity))!.GetForeignKeys()
            .Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(TPrincipal))
            .DeleteBehavior;
    }
}
