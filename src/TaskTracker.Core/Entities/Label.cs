namespace TaskTracker.Core.Entities;

public class Label
{
    public Guid Id { get; set; }

    public Guid TeamId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Color { get; set; } = string.Empty;

    public Team Team { get; set; } = null!;

    public ICollection<TaskLabel> TaskLabels { get; set; } = [];
}
