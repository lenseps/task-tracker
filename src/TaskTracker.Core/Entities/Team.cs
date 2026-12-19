namespace TaskTracker.Core.Entities;

public class Team
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public ICollection<TeamMember> Members { get; set; } = [];

    public ICollection<Project> Projects { get; set; } = [];

    public ICollection<Label> Labels { get; set; } = [];
}
