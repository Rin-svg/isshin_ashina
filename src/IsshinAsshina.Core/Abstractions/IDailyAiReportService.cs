using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IDailyAiReportService
{
    Task<DailyAiReport?> GetLatestAsync(CancellationToken cancellationToken = default);
    Task<DailyAiReport?> GenerateYesterdayAsync(CancellationToken cancellationToken = default);
}
