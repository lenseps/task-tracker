using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the initial values for a task.</summary>
public sealed record CreateTaskRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = string.Empty;

    [Required]
    [MaxLength(5000)]
    public string Description { get; init; } = string.Empty;

    public Guid? AssigneeId { get; init; }

    [EnumDataType(typeof(TaskItemStatus))]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskItemStatus Status { get; init; } = TaskItemStatus.ToDo;

    public DateTimeOffset? DueDate { get; init; }
}
