using System.Text.Json.Serialization;
using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains the public information returned for a task.</summary>
public sealed record TaskResponse(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Description,
    Guid? AssigneeId,
    Guid CreatedById,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] TaskItemStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DueDate);
