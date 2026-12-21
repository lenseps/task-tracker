using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TaskTracker.Core.Entities;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<TaskItem> TaskItems => Set<TaskItem>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<Label> Labels => Set<Label>();

    public DbSet<TaskLabel> TaskLabels => Set<TaskLabel>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateTaskTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        UpdateTaskTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Team>(entity =>
        {
            entity.HasKey(team => team.Id);

            entity.Property(team => team.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(team => team.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.HasMany(team => team.Members)
                .WithOne(member => member.Team)
                .HasForeignKey(member => member.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(team => team.Projects)
                .WithOne(project => project.Team)
                .HasForeignKey(project => project.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(team => team.Labels)
                .WithOne(label => label.Team)
                .HasForeignKey(label => label.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeamMember>(entity =>
        {
            entity.HasKey(member => member.Id);

            entity.HasIndex(member => new { member.TeamId, member.UserId })
                .IsUnique();

            entity.HasIndex(member => member.UserId);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(member => member.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Project>(entity =>
        {
            entity.HasKey(project => project.Id);

            entity.Property(project => project.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(project => project.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.HasIndex(project => project.TeamId);

            entity.HasMany(project => project.TaskItems)
                .WithOne(task => task.Project)
                .HasForeignKey(task => task.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskItem>(entity =>
        {
            entity.HasKey(task => task.Id);

            entity.Property(task => task.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(task => task.Description)
                .IsRequired()
                .HasMaxLength(5000);

            entity.HasIndex(task => task.ProjectId);
            entity.HasIndex(task => task.AssigneeId);
            entity.HasIndex(task => task.Status);
            entity.HasIndex(task => task.DueDate);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(task => task.AssigneeId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(task => task.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(task => task.Comments)
                .WithOne(comment => comment.TaskItem)
                .HasForeignKey(comment => comment.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(task => task.TaskLabels)
                .WithOne(taskLabel => taskLabel.TaskItem)
                .HasForeignKey(taskLabel => taskLabel.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Comment>(entity =>
        {
            entity.HasKey(comment => comment.Id);

            entity.Property(comment => comment.Content)
                .IsRequired()
                .HasMaxLength(4000);

            entity.HasIndex(comment => comment.TaskItemId);
            entity.HasIndex(comment => comment.AuthorId);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(comment => comment.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Label>(entity =>
        {
            entity.HasKey(label => label.Id);

            entity.Property(label => label.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(label => label.Color)
                .IsRequired()
                .HasMaxLength(32);

            entity.HasIndex(label => label.TeamId);

            entity.HasMany(label => label.TaskLabels)
                .WithOne(taskLabel => taskLabel.Label)
                .HasForeignKey(taskLabel => taskLabel.LabelId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskLabel>(entity =>
        {
            entity.HasKey(taskLabel => new { taskLabel.TaskItemId, taskLabel.LabelId });

            entity.HasIndex(taskLabel => taskLabel.LabelId);
        });
    }

    private void UpdateTaskTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<TaskItem>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}
