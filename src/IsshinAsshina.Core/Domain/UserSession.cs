namespace IsshinAsshina.Core.Domain;

public sealed record UserSession(
    Guid UserId,
    string Username,
    UserRole Role,
    DateTimeOffset StartedAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset AbsoluteExpiresAt);
