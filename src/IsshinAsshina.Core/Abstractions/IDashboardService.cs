using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IDashboardService
{
    Task<DashboardSnapshot> GetSnapshotAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default);
}
