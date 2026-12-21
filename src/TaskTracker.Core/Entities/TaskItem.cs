namespace TaskTracker.Core.Entities;

public class TaskItem
{
    private DateTime _createdAtValue;
    private DateTime _updatedAtValue;

    public TaskItem()
    {
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public Guid? AssigneeId { get; set; }

    public Guid CreatedById { get; set; }

    public TaskTracker.Core.Enums.TaskStatus Status { get; set; }

    public DateTime CreatedAt
    {
        get => ToUtc(_createdAtValue);
        set => _createdAtValue = ToUtc(value);
    }

    public DateTime UpdatedAt
    {
        get => ToUtc(_updatedAtValue);
        set => _updatedAtValue = ToUtc(value);
    }

    public DateTime? DueDate { get; set; }

    public Project Project { get; set; } = null!;

    public ICollection<Comment> Comments { get; set; } = [];

    public ICollection<TaskLabel> TaskLabels { get; set; } = [];

    private static DateTime ToUtc(DateTime value)
    {
        // SQLite stores DateTime without Kind, so persisted values are treated as UTC.
        return value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
