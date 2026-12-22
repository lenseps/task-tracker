using System.Text.Json.Serialization;
using TaskTracker.Core.Enums;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains a team the current user belongs to and their role in it.</summary>
public sealed record TeamListItemResponse(
    Guid Id,
    string Name,
    string Description,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] TeamRole Role,
    DateTimeOffset CreatedAt);
