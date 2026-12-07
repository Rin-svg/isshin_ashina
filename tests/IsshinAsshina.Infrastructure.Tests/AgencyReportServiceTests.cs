using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class AgencyReportServiceTests
{
    [Fact]
    public async Task GenerateAsync_CreatesEscapedAdministratorOnlyDailyHtmlReport()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"IsshinAsshina-reports-{Guid.NewGuid():N}");
        var snapshot = new DashboardSnapshot(
            12500m,
            2,
            5,
            8,
            42.5m,
            [],
            [new DashboardTravelClassSales("<VIP>", 3)],
            [new DashboardAnomaly("<script>alert(1)</script>")],
            []);
        var dashboard = new StubDashboardService(snapshot);
        var service = new AgencyReportService(
            dashboard,
            new AdministratorAuthorizationService(),
            new FixedTimeProvider(new DateTimeOffset(2026, 1, 2, 8, 0, 0, TimeSpan.Zero)),
            directory);

        try
        {
            var reportPath = await service.GenerateAsync(1);
            var html = await File.ReadAllTextAsync(reportPath);

            Assert.EndsWith(".html", reportPath);
            Assert.Contains("rapport-journalier", Path.GetFileName(reportPath));
            Assert.Contains(12500m.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + " FCFA", html);
            Assert.Contains("&lt;VIP&gt;", html);
            Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
            Assert.DoesNotContain("<script>", html);
            Assert.Equal(1, dashboard.LastPeriodDays);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task GenerateAsync_RejectsNonAdministratorAndUnsupportedPeriods()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"IsshinAsshina-reports-{Guid.NewGuid():N}");
        var service = new AgencyReportService(
            new StubDashboardService(new DashboardSnapshot(null, 0, 0, 0, 0, [], [], [], [])),
            new CashierAuthorizationService(),
            TimeProvider.System,
            directory);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GenerateAsync(1));

        var administratorService = new AgencyReportService(
            new StubDashboardService(new DashboardSnapshot(null, 0, 0, 0, 0, [], [], [], [])),
            new AdministratorAuthorizationService(),
            TimeProvider.System,
            directory);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => administratorService.GenerateAsync(30));
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task GenerateSalesCsvAsync_ExportsSummaryAndEscapesSpreadsheetFormulas()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"IsshinAsshina-reports-{Guid.NewGuid():N}");
        var snapshot = new DashboardSnapshot(
            12500m,
            2,
            5,
            8,
            42.5m,
            [new DashboardRevenuePoint("06/12", 12500m, 1)],
            [new DashboardTravelClassSales("=IMPORTDATA(\"x\")", 3)],
            [],
            [])
        {
            CancelledReservationCount = 2,
            RefundedAmount = 2500m,
            SalesByRoute = [new DashboardRouteSales("Abidjan → Bouaké", 3, 12500m)]
        };
        var service = new AgencyReportService(
            new StubDashboardService(snapshot),
            new AdministratorAuthorizationService(),
            new FixedTimeProvider(new DateTimeOffset(2026, 1, 2, 8, 0, 0, TimeSpan.Zero)),
            directory);

        try
        {
            var reportPath = await service.GenerateSalesCsvAsync(1);
            var csv = await File.ReadAllTextAsync(reportPath);

            Assert.EndsWith(".csv", reportPath);
            Assert.Contains("Revenus encaissés", csv);
            Assert.Contains("12500.00", csv);
            Assert.Contains("Réservations annulées;2", csv);
            Assert.Contains("Montant remboursé;;2500.00", csv);
            Assert.Contains("Ventes par trajet", csv);
            Assert.Contains("'=IMPORTDATA", csv);
            Assert.DoesNotContain("Élodie", csv);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private sealed class StubDashboardService(DashboardSnapshot snapshot) : IDashboardService
    {
        public int LastPeriodDays { get; private set; }

        public Task<DashboardSnapshot> GetSnapshotAsync(
            int periodDays,
            Guid? routeId = null,
            CancellationToken cancellationToken = default)
        {
            LastPeriodDays = periodDays;
            return Task.FromResult(snapshot);
        }
    }

    private sealed class AdministratorAuthorizationService : IAuthorizationService
    {
        public bool IsInRole(params UserRole[] allowedRoles) => allowedRoles.Contains(UserRole.Administrator);

        public void RequireRole(params UserRole[] allowedRoles)
        {
            if (!IsInRole(allowedRoles))
            {
                throw new UnauthorizedAccessException();
            }
        }
    }

    private sealed class CashierAuthorizationService : IAuthorizationService
    {
        public bool IsInRole(params UserRole[] allowedRoles) => allowedRoles.Contains(UserRole.Cashier);

        public void RequireRole(params UserRole[] allowedRoles)
        {
            if (!IsInRole(allowedRoles))
            {
                throw new UnauthorizedAccessException();
            }
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
