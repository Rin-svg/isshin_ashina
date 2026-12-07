using System.Text;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Invoices;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Reports;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class DailyAiReportEmailServiceTests
{
    [Fact]
    public async Task SendIfNotSentAsync_SendsPdfToActiveAdministratorsOnlyAndRecordsDelivery()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var administrator = new UserAccount(
            "admin",
            "password-hash",
            UserRole.Administrator,
            "admin@example.com");
        context.Users.Add(administrator);
        context.Users.Add(new UserAccount(
            "cashier",
            "password-hash",
            UserRole.Cashier,
            "cashier@example.com"));
        var report = new DailyAiReport(
            new DateOnly(2026, 12, 6),
            new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero),
            "**Résultats**\n- 4 départs prévus.");
        context.DailyAiReports.Add(report);
        await context.SaveChangesAsync();

        var transport = new StubDailyAiReportEmailTransport();
        var service = CreateEmailService(context, transport);
        await service.SendIfNotSentAsync(report);
        await service.SendIfNotSentAsync(report);

        Assert.Equal(1, transport.SendCount);
        Assert.Equal(["admin@example.com"], transport.Recipients);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(transport.Pdf[..5]));
        Assert.NotNull(report.EmailSentAtUtc);
        Assert.NotNull((await context.DailyAiReports.SingleAsync()).EmailSentAtUtc);
    }

    [Fact]
    public async Task PdfService_ExportsStyledPdfToReportsDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"isshin-report-{Guid.NewGuid():N}");
        try
        {
            var service = new DailyAiReportPdfService(directory);
            var path = await service.GenerateAsync(new DailyAiReport(
                new DateOnly(2026, 12, 6),
                new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero),
                "**Résultats**\n- 4 départs prévus.\n\n**Recommandation**\n- Maintenir le suivi."));

            var pdf = await File.ReadAllBytesAsync(path);
            Assert.EndsWith("rapport-ia-2026-12-06.pdf", path, StringComparison.Ordinal);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf[..5]));
            Assert.True(pdf.Length > 1000);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static DailyAiReportEmailService CreateEmailService(
        IsshinDbContext context,
        StubDailyAiReportEmailTransport transport) =>
        new(
            context,
            new SmtpEmailSettings(
                "smtp.example.com",
                587,
                "reports@example.com",
                "secret",
                "reports@example.com",
                "Isshin Asshina"),
            transport,
            TimeProvider.System,
            NullLogger<DailyAiReportEmailService>.Instance);

    private static async Task<SqliteConnection> CreateDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        return connection;
    }

    private static IsshinDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);

    private sealed class StubDailyAiReportEmailTransport : IDailyAiReportEmailTransport
    {
        public int SendCount { get; private set; }
        public IReadOnlyList<string> Recipients { get; private set; } = [];
        public byte[] Pdf { get; private set; } = [];

        public Task SendAsync(
            SmtpEmailSettings settings,
            IReadOnlyList<string> recipients,
            DateOnly reportDate,
            ReadOnlyMemory<byte> pdf,
            CancellationToken cancellationToken = default)
        {
            SendCount++;
            Recipients = recipients;
            Pdf = pdf.ToArray();
            return Task.CompletedTask;
        }
    }
}
