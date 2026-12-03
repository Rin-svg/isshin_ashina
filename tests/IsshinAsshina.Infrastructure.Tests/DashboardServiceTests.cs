using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class DashboardServiceTests
{
    [Fact]
    public async Task Snapshot_UsesRecordedSalesAndUpcomingSeatOccupancy()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var (route, departures) = await fixture.AddDeparturesAsync();

        var reserved = new ReservationEntity(
            departures[0].Id,
            "A01",
            "Voyageur privé",
            fixture.Clock.GetUtcNow().AddMinutes(-30),
            "VIP",
            12000m);
        var paid = new ReservationEntity(
            departures[1].Id,
            "A02",
            "Autre voyageur",
            fixture.Clock.GetUtcNow().AddMinutes(-15),
            "Simple",
            5000m);
        paid.MarkPaid();
        fixture.Context.Reservations.AddRange(reserved, paid);
        await fixture.Context.SaveChangesAsync();

        var snapshot = await fixture.Service.GetSnapshotAsync(7, route.Id);

        Assert.Equal(2, snapshot.DepartureCount);
        Assert.Equal(1, snapshot.DeparturesToday);
        Assert.Equal(2, snapshot.ActiveReservationCount);
        Assert.Equal(10m, snapshot.OccupancyPercentage);
        Assert.Equal(5000m, snapshot.Revenue);
        Assert.Equal(new DashboardTravelClassSales("Simple", 1), Assert.Single(snapshot.TopTravelClasses));
        Assert.DoesNotContain("Voyageur privé", System.Text.Json.JsonSerializer.Serialize(snapshot));
    }

    [Fact]
    public async Task Snapshot_HidesFinancialMetricsFromControllers()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Controller);
        var (_, departures) = await fixture.AddDeparturesAsync();
        var paid = new ReservationEntity(
            departures[0].Id,
            "A01",
            "Voyageur",
            fixture.Clock.GetUtcNow().AddMinutes(-15),
            "Confort",
            8500m);
        paid.MarkPaid();
        fixture.Context.Reservations.Add(paid);
        await fixture.Context.SaveChangesAsync();

        var snapshot = await fixture.Service.GetSnapshotAsync(30);

        Assert.Null(snapshot.Revenue);
        Assert.Empty(snapshot.RevenueHistory);
        Assert.Equal(1, snapshot.ActiveReservationCount);
    }

    [Fact]
    public async Task Snapshot_FlagsRevenueOutsideTheRecentStatisticalRange()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Administrator);
        var (_, departures) = await fixture.AddDeparturesAsync();
        var reservations = Enumerable.Range(1, 8)
            .Select(index =>
            {
                var createdAt = index == 1
                    ? fixture.Clock.GetUtcNow().AddMinutes(-30)
                    : fixture.Clock.GetUtcNow().AddDays(-(index - 1)).AddMinutes(-30);
                var reservation = new ReservationEntity(
                    departures[0].Id,
                    $"A{index:D2}",
                    $"Voyageur {index}",
                    createdAt,
                    "Simple",
                    index == 1 ? 30000m : 5000m);
                reservation.MarkPaid();
                return reservation;
            })
            .ToArray();
        fixture.Context.Reservations.AddRange(reservations);
        await fixture.Context.SaveChangesAsync();

        var snapshot = await fixture.Service.GetSnapshotAsync(30);

        Assert.Contains(snapshot.Anomalies, anomaly => anomaly.Message.Contains("supérieurs", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Snapshot_AlertsForUnderfilledDeparturesAndUpcomingMaintenance()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Administrator);
        var (route, departures) = await fixture.AddDeparturesAsync();
        var bus = await fixture.Context.Buses.SingleAsync(candidate => candidate.Id == departures[0].BusId);
        bus.SetMaintenanceDueAt(fixture.Clock.GetUtcNow().AddDays(30));

        var secondBus = new Bus("AA-200-AA", 10);
        var lowFillDeparture = new Departure(
            route.Id,
            bus.Id,
            departures[0].DepartureAt.AddDays(1),
            departures[0].ArrivalAt.AddDays(1));
        var thresholdDeparture = new Departure(
            route.Id,
            secondBus.Id,
            lowFillDeparture.DepartureAt.AddHours(1),
            lowFillDeparture.ArrivalAt.AddHours(1));
        fixture.Context.AddRange(secondBus, lowFillDeparture, thresholdDeparture);
        for (var index = 0; index < 4; index++)
        {
            fixture.Context.Reservations.Add(new ReservationEntity(
                lowFillDeparture.Id,
                $"A{index + 1:D2}",
                $"Voyageur {index + 1}",
                fixture.Clock.GetUtcNow(),
                "Simple",
                5000m));
        }

        var cancelled = new ReservationEntity(
            lowFillDeparture.Id,
            "A05",
            "Voyageur annulé",
            fixture.Clock.GetUtcNow(),
            "Simple",
            5000m);
        cancelled.Cancel();
        fixture.Context.Reservations.Add(cancelled);
        for (var index = 0; index < 5; index++)
        {
            fixture.Context.Reservations.Add(new ReservationEntity(
                thresholdDeparture.Id,
                $"B{index + 1:D2}",
                $"Autre voyageur {index + 1}",
                fixture.Clock.GetUtcNow(),
                "Simple",
                5000m));
        }

        await fixture.Context.SaveChangesAsync();

        var snapshot = await fixture.Service.GetSnapshotAsync(30);

        Assert.Contains(snapshot.Anomalies, anomaly =>
            anomaly.Message.Contains("AA-100-AA", StringComparison.Ordinal)
            && anomaly.Message.Contains("sous-rempli", StringComparison.Ordinal));
        Assert.DoesNotContain(snapshot.Anomalies, anomaly =>
            anomaly.Message.Contains("AA-200-AA", StringComparison.Ordinal)
            && anomaly.Message.Contains("sous-rempli", StringComparison.Ordinal));
        Assert.Contains(snapshot.Anomalies, anomaly =>
            anomaly.Message.Contains("AA-100-AA", StringComparison.Ordinal)
            && anomaly.Message.Contains("Maintenance", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Snapshot_RequiresAnAuthenticatedRoleAndValidPeriod()
    {
        await using var fixture = await CreateFixtureAsync(null);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.GetSnapshotAsync(30));

        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => fixture.Service.GetSnapshotAsync(365));
    }

    private static async Task<DashboardFixture> CreateFixtureAsync(UserRole? role)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var session = new UserSessionService(clock);
        if (role is { } sessionRole)
        {
            session.Start(new AuthenticationResult(true, Guid.NewGuid(), "operator", sessionRole));
        }

        var service = new DashboardService(context, new AuthorizationService(session), session, clock);
        return new DashboardFixture(connection, context, clock, session, service);
    }

    private sealed class DashboardFixture(
        SqliteConnection connection,
        IsshinDbContext context,
        FixedTimeProvider clock,
        UserSessionService session,
        DashboardService service) : IAsyncDisposable
    {
        public IsshinDbContext Context { get; } = context;
        public FixedTimeProvider Clock { get; } = clock;
        public UserSessionService Session { get; } = session;
        public DashboardService Service { get; } = service;

        public async Task<(Route Route, IReadOnlyList<Departure> Departures)> AddDeparturesAsync()
        {
            var localNow = TimeZoneInfo.ConvertTime(Clock.GetUtcNow(), TimeZoneInfo.Local);
            var middayLocal = new DateTimeOffset(localNow.Date.AddHours(12), localNow.Offset);
            if (middayLocal <= localNow)
            {
                middayLocal = middayLocal.AddDays(1);
            }

            var bus = new Bus("AA-100-AA", 10);
            var route = new Route("Abidjan", "Bouaké", 120);
            var firstDepartureAt = middayLocal.ToUniversalTime();
            var departures = new[]
            {
                new Departure(route.Id, bus.Id, firstDepartureAt, firstDepartureAt.AddHours(2)),
                new Departure(
                    route.Id,
                    bus.Id,
                    firstDepartureAt.AddDays(2),
                    firstDepartureAt.AddDays(2).AddHours(2))
            };
            Context.AddRange(bus, route);
            Context.Departures.AddRange(departures);
            await Context.SaveChangesAsync();
            return (route, departures);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
