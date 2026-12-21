namespace TaskTracker.Core.Entities;

public class TaskItem
{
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

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? DueDate { get; set; }

    public Project Project { get; set; } = null!;

    public ICollection<Comment> Comments { get; set; } = [];

    public ICollection<TaskLabel> TaskLabels { get; set; } = [];
}
