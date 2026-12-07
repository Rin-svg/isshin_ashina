using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IDailyAiReportPdfService
{
    Task<string> GenerateAsync(DailyAiReport report, CancellationToken cancellationToken = default);
}
