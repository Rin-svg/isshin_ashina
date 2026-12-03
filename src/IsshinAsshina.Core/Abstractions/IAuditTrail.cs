namespace IsshinAsshina.Core.Abstractions;

public interface IAuditTrail
{
    Task AppendAsync(
        string action,
        string entityType,
        string entityId,
        Guid? actorUserId = null,
        CancellationToken cancellationToken = default);

    Task<bool> VerifyIntegrityAsync(CancellationToken cancellationToken = default);
}
