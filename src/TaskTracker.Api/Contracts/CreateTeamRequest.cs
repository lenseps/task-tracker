using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the name and description for a new team.</summary>
public sealed record CreateTeamRequest
{
    [Required]
    public string Name { get; init; } = string.Empty;

    [Required]
    public string Description { get; init; } = string.Empty;
}
