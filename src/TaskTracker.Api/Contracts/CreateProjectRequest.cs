using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the name and description for a project.</summary>
public sealed record CreateProjectRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required]
    [MaxLength(2000)]
    public string Description { get; init; } = string.Empty;
}
