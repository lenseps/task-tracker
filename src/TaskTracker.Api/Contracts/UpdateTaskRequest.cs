using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the mutable task fields to replace.</summary>
public sealed record UpdateTaskRequest
{
    [Required]
    [MaxLength(200)]
    public required string Title { get; init; }

    [Required]
    [MaxLength(5000)]
    public required string Description { get; init; }

    [EnumDataType(typeof(TaskItemStatus))]
    [JsonConverter(typeof(TaskStatusInputConverter))]
    public required TaskItemStatus Status { get; init; }

    public Guid? AssigneeId { get; init; }

    public DateTimeOffset? DueDate { get; init; }
}
