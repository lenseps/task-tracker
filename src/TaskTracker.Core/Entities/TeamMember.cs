using TaskTracker.Core.Enums;

namespace TaskTracker.Core.Entities;

public class TeamMember
{
    public Guid Id { get; set; }

    public Guid TeamId { get; set; }

    public Guid UserId { get; set; }

    public TeamRole Role { get; set; }

    public DateTime JoinedAt { get; set; }

    public Team Team { get; set; } = null!;
}
