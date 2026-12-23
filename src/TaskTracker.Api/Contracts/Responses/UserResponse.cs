namespace TaskTracker.Api.Contracts;

/// <summary>Contains the public information returned for a registered user.</summary>
public sealed record UserResponse(Guid Id, string Email, string UserName);
