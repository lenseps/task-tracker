using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the name and color for a label.</summary>
public sealed record CreateLabelRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Color { get; init; } = string.Empty;
}
