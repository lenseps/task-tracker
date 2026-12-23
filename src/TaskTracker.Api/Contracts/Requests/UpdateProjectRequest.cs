using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the updated name and description for a project.</summary>
public sealed record UpdateProjectRequest
{
    [Required]
    [MaxLength(100)]
    public required string Name { get; init; }

    [Required]
    [MaxLength(2000)]
    public required string Description { get; init; }
}
