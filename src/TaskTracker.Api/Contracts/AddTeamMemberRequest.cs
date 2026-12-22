using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Identifies a registered user to add to a team.</summary>
public sealed record AddTeamMemberRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;
}
