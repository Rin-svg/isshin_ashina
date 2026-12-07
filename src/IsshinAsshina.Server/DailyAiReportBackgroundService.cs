using System.Globalization;
using IsshinAsshina.Infrastructure;
using IsshinAsshina.Infrastructure.Reports;

namespace IsshinAsshina.Server;

public sealed class DailyAiReportBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<DailyAiReportBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var previousLocalDay = DateOnly.FromDateTime(
                    TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZoneInfo.Local).DateTime).AddDays(-1);
                await using var scope = scopeFactory.CreateAsyncScope();
                var generator = scope.ServiceProvider.GetRequiredService<DailyAiReportGenerator>();
                var report = await generator.GenerateIfMissingAsync(previousLocalDay, stoppingToken);
                if (report is not null)
                {
                    var emailService = scope.ServiceProvider.GetRequiredService<DailyAiReportEmailService>();
                    await emailService.SendIfNotSentAsync(report, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Le rapport IA quotidien n'a pas pu être généré; une nouvelle tentative sera faite.");
            }

            await Task.Delay(RetryInterval, timeProvider, stoppingToken);
        }
    }
}
