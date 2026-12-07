using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class DailyAiReportGeneratorTests
{
    [Fact]
    public async Task GenerateIfMissingAsync_UsesAggregatesAndStoresOnlyOneReportPerDay()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<IsshinDbContext>()
            .UseSqlite(connection)
            .Options;
        var now = new DateTimeOffset(2026, 1, 3, 12, 0, 0, TimeSpan.Zero);
        var reportDate = GetPreviousLocalDate(now);
        var (startUtc, _) = GetUtcDayRange(reportDate);
        var assistant = new StubAgencyAssistant();
        await using var context = new IsshinDbContext(options, TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var route = new Route("Abidjan", "Bouaké", 240);
        var bus = new Bus("AA-101-AA", 40);
        var departure = new Departure(route.Id, bus.Id, startUtc.AddHours(8), startUtc.AddHours(12));
        var paidReservation = new ReservationEntity(
            departure.Id,
            "A1",
            "Nom privé test",
            startUtc.AddHours(1),
            "Confort",
            5000m);
        paidReservation.MarkPaid(startUtc.AddHours(2));
        context.AddRange(route, bus, departure, paidReservation);
        context.ReservationRefundTransactions.Add(
            new ReservationRefundTransaction(paidReservation.Id, 1000m, startUtc.AddHours(3)));
        await context.SaveChangesAsync();

        var generator = CreateGenerator(context, assistant, now);
        var firstReport = await generator.GenerateIfMissingAsync(reportDate);
        var secondReport = await generator.GenerateIfMissingAsync(reportDate);

        Assert.NotNull(firstReport);
        Assert.Equal(reportDate, firstReport.ReportDate);
        Assert.Equal("Rapport généré.", firstReport.Content);
        Assert.Equal(firstReport, secondReport);
        Assert.Equal(1, assistant.RequestCount);
        Assert.Equal(reportDate, assistant.ReportDate);
        Assert.DoesNotContain("Nom privé test", assistant.Snapshot!.ToString());
        Assert.Equal(4000m, assistant.Snapshot!.Revenue);
        Assert.Equal(1, assistant.Snapshot.DepartureCount);
        Assert.Equal(1, assistant.Snapshot.ActiveReservationCount);
        Assert.Equal(2.5m, assistant.Snapshot.OccupancyPercentage);
        Assert.Equal(1000m, assistant.Snapshot.RefundedAmount);
        Assert.Single(await context.DailyAiReports.ToListAsync());
    }

    [Fact]
    public async Task GenerateIfMissingAsync_RejectsUnavailableAssistantWithoutSavingReport()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<IsshinDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new IsshinDbContext(options, TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var assistant = new StubAgencyAssistant(available: false);
        var generator = CreateGenerator(context, assistant, DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => generator.GenerateIfMissingAsync(new DateOnly(2026, 1, 2)));

        Assert.Empty(await context.DailyAiReports.ToListAsync());
    }

    private static DailyAiReportGenerator CreateGenerator(
        IsshinDbContext context,
        StubAgencyAssistant assistant,
        DateTimeOffset now) =>
        new(
            context,
            assistant,
            new FixedTimeProvider(now),
            NullLogger<DailyAiReportGenerator>.Instance);

    private static DateOnly GetPreviousLocalDate(DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local).DateTime).AddDays(-1);

    private static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcDayRange(DateOnly date)
    {
        var timeZone = TimeZoneInfo.Local;
        return (
            new DateTimeOffset(
                TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), timeZone),
                TimeSpan.Zero),
            new DateTimeOffset(
                TimeZoneInfo.ConvertTimeToUtc(
                    date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified),
                    timeZone),
                TimeSpan.Zero));
    }

    private sealed class StubAgencyAssistant(bool available = true) : IAgencyAssistant
    {
        public int RequestCount { get; private set; }
        public DateOnly? ReportDate { get; private set; }
        public DashboardSnapshot? Snapshot { get; private set; }

        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(available);

        public Task<AssistantResult> AskAsync(
            string question,
            DashboardSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("Daily report generation should use the dedicated method.");
        }

        public Task<AssistantResult> GenerateDailyReportAsync(
            DateOnly reportDate,
            DashboardSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            RequestCount++;
            ReportDate = reportDate;
            Snapshot = snapshot;
            return Task.FromResult(new AssistantResult(true, "Rapport généré."));
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
