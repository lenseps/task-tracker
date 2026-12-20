using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the credentials and username for a new account.</summary>
public sealed record RegisterRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;

    [Required]
    public string UserName { get; init; } = string.Empty;
}
