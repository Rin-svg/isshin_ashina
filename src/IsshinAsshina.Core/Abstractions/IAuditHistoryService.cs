using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IAuditHistoryService
{
    Task<IReadOnlyList<AuditHistoryItem>> GetRecentEntriesAsync(
        int limit = 100,
        CancellationToken cancellationToken = default);
}
