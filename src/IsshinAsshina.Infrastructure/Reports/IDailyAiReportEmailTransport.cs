using IsshinAsshina.Infrastructure.Invoices;

namespace IsshinAsshina.Infrastructure.Reports;

public interface IDailyAiReportEmailTransport
{
    Task SendAsync(
        SmtpEmailSettings settings,
        IReadOnlyList<string> recipients,
        DateOnly reportDate,
        ReadOnlyMemory<byte> pdf,
        CancellationToken cancellationToken = default);
}
