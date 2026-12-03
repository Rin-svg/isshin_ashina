using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class ReservationServiceTests
{
    [Fact]
    public async Task ReservationOperations_RequireAuthorizedRole()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Controller);
        var departure = await fixture.AddDepartureAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Voyageur"));
    }

    [Fact]
    public async Task GetDeparturesAsync_ReturnsSeatCapacityAndOrdersDepartures()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var firstBus = new Bus("AA-100-AA", 40);
        var secondBus = new Bus("AA-200-AA", 32);
        var route = new Route("Abidjan", "Bouaké", 120);
        var earlierDeparture = new Departure(
            route.Id,
            firstBus.Id,
            fixture.Clock.GetUtcNow().AddHours(1),
            fixture.Clock.GetUtcNow().AddHours(3));
        var laterDeparture = new Departure(
            route.Id,
            secondBus.Id,
            fixture.Clock.GetUtcNow().AddHours(4),
            fixture.Clock.GetUtcNow().AddHours(6));
        fixture.Context.AddRange(firstBus, secondBus, route, laterDeparture, earlierDeparture);
        await fixture.Context.SaveChangesAsync();

        var departures = await fixture.Service.GetDeparturesAsync();

        Assert.Equal(
            new[] { earlierDeparture.Id, laterDeparture.Id },
            departures.Select(departure => departure.Id));
        Assert.Equal(new[] { 40, 32 }, departures.Select(departure => departure.SeatCapacity));
    }

    [Fact]
    public async Task ReserveAsync_ReturnsAvailableSeatsAndRejectsDuplicateSeat()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();

        var availableBefore = await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id);
        Assert.Contains("A01", availableBefore);

        var reservationId = await fixture.Service.ReserveAsync(departure.Id, " a01 ", " Voyageur ");

        var availableAfter = await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id);
        Assert.DoesNotContain("A01", availableAfter);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Autre voyageur"));

        var reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal("A01", reservation.SeatNumber);
        Assert.Equal("Voyageur", reservation.PassengerName);
    }

    [Fact]
    public async Task ReserveAsync_StoresTheSelectedTravelClassAndFareSnapshot()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var travelClass = new TravelClass("Confort", 8500m);
        fixture.Context.TravelClasses.Add(travelClass);
        await fixture.Context.SaveChangesAsync();

        var reservationId = await fixture.Service.ReserveAsync(
            departure.Id,
            "A03",
            "Voyageur",
            travelClass.Id);
        var reservation = await fixture.Context.Reservations
            .SingleAsync(candidate => candidate.Id == reservationId);

        Assert.Equal("Confort", reservation.TravelClassName);
        Assert.Equal(8500m, reservation.FareAmount);
        Assert.Equal(new TravelClassListItem(travelClass.Id, "Confort", 8500m),
            Assert.Single(await fixture.Service.GetTravelClassesForSaleAsync()));
    }

    [Fact]
    public async Task ReservationLifecycle_AllowsPaidBoardingAndCancelledSeats()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var departure = await fixture.AddDepartureAsync();
        var reservationId = await fixture.Service.ReserveAsync(departure.Id, "A02", "Voyageur");

        await fixture.Service.MarkPaidAsync(reservationId);
        var reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal(fixture.Clock.GetUtcNow(), reservation.PaidAtUtc);

        await fixture.Service.CancelAsync(reservationId);

        reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == reservationId);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);

        var available = await fixture.Service.GetAvailableSeatNumbersAsync(departure.Id);
        Assert.Contains("A02", available);

        var replacementId = await fixture.Service.ReserveAsync(departure.Id, "A02", "Nouveau voyageur");
        await fixture.Service.MarkPaidAsync(replacementId);

        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "controller",
            UserRole.Controller));
        await fixture.Service.MarkBoardedAsync(replacementId);

        reservation = await fixture.Context.Reservations.SingleAsync(candidate => candidate.Id == replacementId);
        Assert.Equal(ReservationStatus.Boarded, reservation.Status);
    }

    [Fact]
    public async Task ReserveAsync_RejectsPastDepartureUnavailableBusAndInvalidSeat()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);
        var bus = new Bus("AA-100-AA", 40);
        bus.SetStatus(BusStatus.InMaintenance);
        var route = new Route("Abidjan", "Bouaké", 120);
        var departure = new Departure(
            route.Id,
            bus.Id,
            fixture.Clock.GetUtcNow().AddHours(1),
            fixture.Clock.GetUtcNow().AddHours(3));
        fixture.Context.AddRange(bus, route, departure);
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Voyageur"));

        bus.SetStatus(BusStatus.Available);
        await fixture.Context.SaveChangesAsync();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A99", "Voyageur"));

        fixture.Clock.Advance(TimeSpan.FromHours(2));
        fixture.Session.End();
        fixture.Session.Start(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ReserveAsync(departure.Id, "A01", "Voyageur"));
    }

    private static async Task<ReservationFixture> CreateFixtureAsync(UserRole role)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options);
        await context.Database.MigrateAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var session = new UserSessionService(clock);
        session.Start(new AuthenticationResult(true, Guid.NewGuid(), "cashier", role));
        var authorization = new AuthorizationService(session);
        var service = new ReservationService(context, authorization, clock);
        return new ReservationFixture(connection, context, clock, session, service);
    }

    private sealed class ReservationFixture(
        SqliteConnection connection,
        IsshinDbContext context,
        FixedTimeProvider clock,
        UserSessionService session,
        ReservationService service) : IAsyncDisposable
    {
        public IsshinDbContext Context { get; } = context;
        public FixedTimeProvider Clock { get; } = clock;
        public UserSessionService Session { get; } = session;
        public ReservationService Service { get; } = service;

        public async Task<Departure> AddDepartureAsync()
        {
            var bus = new Bus("AA-100-AA", 40);
            var route = new Route("Abidjan", "Bouaké", 120);
            var departure = new Departure(
                route.Id,
                bus.Id,
                Clock.GetUtcNow().AddHours(1),
                Clock.GetUtcNow().AddHours(3));
            Context.AddRange(bus, route, departure);
            await Context.SaveChangesAsync();
            return departure;
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }
}
