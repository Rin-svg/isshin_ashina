using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.Infrastructure;

public sealed class DailyAiReportService(
    IsshinDbContext context,
    IAuthorizationService authorizationService,
    DailyAiReportGenerator generator,
    DailyAiReportEmailService emailService,
    TimeProvider timeProvider,
    ILogger<DailyAiReportService> logger) : IDailyAiReportService
{
    public async Task<DailyAiReport?> GetLatestAsync(CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        return await context.DailyAiReports.AsNoTracking()
            .OrderByDescending(report => report.ReportDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<DailyAiReport?> GenerateYesterdayAsync(CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator);
        var yesterday = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZoneInfo.Local).DateTime).AddDays(-1);
        return GenerateAndSendAsync(yesterday, cancellationToken);
    }

    private async Task<DailyAiReport?> GenerateAndSendAsync(
        DateOnly reportDate,
        CancellationToken cancellationToken)
    {
        var report = await generator.GenerateIfMissingAsync(reportDate, cancellationToken);
        if (report is not null)
        {
            try
            {
                await emailService.SendIfNotSentAsync(report, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Le rapport IA du {ReportDate} est disponible, mais son courriel n'a pas été envoyé. Le service réessaiera.",
                    report.ReportDate);
            }
        }

        return report;
    }
}
