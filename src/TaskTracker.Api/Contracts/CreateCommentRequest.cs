using System.ComponentModel.DataAnnotations;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the content for a new comment.</summary>
public sealed record CreateCommentRequest
{
    [Required]
    [MaxLength(4000)]
    public string Content { get; init; } = string.Empty;
}
