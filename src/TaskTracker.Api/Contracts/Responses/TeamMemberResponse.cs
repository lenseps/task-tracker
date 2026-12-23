using System.Text.Json.Serialization;
using TaskTracker.Core.Enums;

namespace TaskTracker.Api.Contracts;

/// <summary>Contains public identity and membership information for a team member.</summary>
public sealed record TeamMemberResponse(
    Guid UserId,
    string? Email,
    string? UserName,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] TeamRole Role,
    DateTimeOffset JoinedAt);
