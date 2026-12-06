using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure;

public sealed class DailyAiReportService(
    IsshinDbContext context,
    IAuthorizationService authorizationService,
    DailyAiReportGenerator generator,
    TimeProvider timeProvider) : IDailyAiReportService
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
        return generator.GenerateIfMissingAsync(yesterday, cancellationToken);
    }
}
