namespace TaskTracker.Api.Contracts;

/// <summary>Optional filters for searching tasks visible to the current user.</summary>
public sealed record TaskSearchRequest
{
    public Guid? ProjectId { get; init; }

    public string? Status { get; init; }

    public Guid? AssigneeId { get; init; }

    public Guid? LabelId { get; init; }

    public DateTimeOffset? DueDateFrom { get; init; }

    public DateTimeOffset? DueDateTo { get; init; }

    public string? Search { get; init; }
}
