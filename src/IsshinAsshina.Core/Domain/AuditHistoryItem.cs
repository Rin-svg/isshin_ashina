namespace IsshinAsshina.Core.Domain;

public sealed record AuditHistoryItem(
    long Id,
    DateTimeOffset OccurredAtUtc,
    string? ActorUsername,
    string Action,
    string EntityType,
    string EntityId);
