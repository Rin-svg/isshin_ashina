using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class FleetManagementServiceTests
{
    [Fact]
    public async Task FleetOperations_RequireAdministratorSession()
    {
        await using var fixture = await CreateFixtureAsync(UserRole.Cashier);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Service.GetBusesAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Service.AddBusAsync("AA-100-AA", 40));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.SetBusMaintenanceDueAsync(Guid.NewGuid(), DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Service.DeleteRouteAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.UpdateRouteAsync(Guid.NewGuid(), "Abidjan", "Bouaké", 120));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Service.DeleteBusAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task AddBusAsync_NormalizesRegistrationAndRejectsDuplicate()
    {
        await using var fixture = await CreateFixtureAsync();

        var busId = await fixture.Service.AddBusAsync(" aa-100-aa ", 40);

        var bus = await fixture.Context.Buses.SingleAsync();
        Assert.Equal(busId, bus.Id);
        Assert.Equal("AA-100-AA", bus.Registration);
        await Assert.ThrowsAsync<DbUpdateException>(
            () => fixture.Service.AddBusAsync("AA-100-AA", 45));
    }

    [Fact]
    public async Task SetBusMaintenanceDueAsync_UpdatesAndClearsMaintenanceDate()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        fixture.Context.Buses.Add(bus);
        await fixture.Context.SaveChangesAsync();
        var dueAtUtc = fixture.Clock.GetUtcNow().AddDays(10);

        await fixture.Service.SetBusMaintenanceDueAsync(bus.Id, dueAtUtc);

        Assert.Equal(dueAtUtc, (await fixture.Context.Buses.SingleAsync()).MaintenanceDueAtUtc);
        await fixture.Service.SetBusMaintenanceDueAsync(bus.Id, null);
        Assert.Null((await fixture.Context.Buses.SingleAsync()).MaintenanceDueAtUtc);
    }

    [Fact]
    public async Task GetDeparturesAsync_ReturnsDeparturesOrderedByUtcTime()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 120);
        var laterDepartureAt = fixture.Clock.GetUtcNow().AddHours(2);
        var earlierDepartureAt = laterDepartureAt.AddHours(-1);
        var laterDeparture = new Departure(
            route.Id, bus.Id, laterDepartureAt, laterDepartureAt.AddMinutes(route.DurationMinutes));
        var earlierDeparture = new Departure(
            route.Id, bus.Id, earlierDepartureAt, earlierDepartureAt.AddMinutes(route.DurationMinutes));
        fixture.Context.AddRange(bus, route, laterDeparture, earlierDeparture);
        await fixture.Context.SaveChangesAsync();

        var departures = await fixture.Service.GetDeparturesAsync();

        Assert.Equal(
            new[] { earlierDeparture.Id, laterDeparture.Id },
            departures.Select(departure => departure.Id));
    }

    [Fact]
    public async Task ScheduleDepartureAsync_RejectsOverlapAndAllowsAdjacentDeparture()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 120);
        var firstDepartureAt = fixture.Clock.GetUtcNow().AddHours(1);
        fixture.Context.AddRange(
            bus,
            route,
            new Departure(route.Id, bus.Id, firstDepartureAt, firstDepartureAt.AddHours(2)));
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ScheduleDepartureAsync(route.Id, bus.Id, firstDepartureAt.AddMinutes(30)));

        var nextDepartureId = await fixture.Service.ScheduleDepartureAsync(
            route.Id,
            bus.Id,
            firstDepartureAt.AddHours(2));

        Assert.NotEqual(Guid.Empty, nextDepartureId);
        Assert.Equal(2, await fixture.Context.Departures.CountAsync());
    }

    [Fact]
    public async Task ScheduleDepartureAsync_RejectsUnavailableBusAndPastDeparture()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        bus.SetStatus(BusStatus.InMaintenance);
        var route = new Route("Abidjan", "Bouaké", 120);
        fixture.Context.AddRange(bus, route);
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ScheduleDepartureAsync(route.Id, bus.Id, fixture.Clock.GetUtcNow().AddHours(1)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => fixture.Service.ScheduleDepartureAsync(route.Id, bus.Id, fixture.Clock.GetUtcNow().AddMinutes(-1)));
    }

    [Fact]
    public async Task SetBusStatusAsync_PreventsTakingBusOutOfServiceWithFutureDeparture()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 120);
        var departureAt = fixture.Clock.GetUtcNow().AddHours(1);
        fixture.Context.AddRange(bus, route, new Departure(
            route.Id,
            bus.Id,
            departureAt,
            departureAt.AddMinutes(route.DurationMinutes)));
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.SetBusStatusAsync(bus.Id, BusStatus.InMaintenance));

        for (var interval = 0; interval < 13; interval++)
        {
            fixture.Clock.Advance(TimeSpan.FromMinutes(19));
            fixture.Session.RecordActivity();
        }

        await fixture.Service.SetBusStatusAsync(bus.Id, BusStatus.OutOfService);
        Assert.Equal(BusStatus.OutOfService, (await fixture.Context.Buses.SingleAsync()).Status);
    }

    [Fact]
    public async Task DeleteBusAsync_RemovesBusWithoutDepartures()
    {
        await using var fixture = await CreateFixtureAsync();
        var busId = await fixture.Service.AddBusAsync("AA-100-AA", 40);

        await fixture.Service.DeleteBusAsync(busId);

        Assert.Empty(await fixture.Context.Buses.ToListAsync());
    }

    [Fact]
    public async Task DeleteBusAsync_RejectsBusWithDepartures()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 120);
        var departureAt = fixture.Clock.GetUtcNow().AddHours(1);
        fixture.Context.AddRange(bus, route, new Departure(
            route.Id,
            bus.Id,
            departureAt,
            departureAt.AddMinutes(route.DurationMinutes)));
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Service.DeleteBusAsync(bus.Id));
        Assert.Single(await fixture.Context.Buses.ToListAsync());
    }

    [Fact]
    public async Task DeleteBusAsync_RejectsUnknownBus()
    {
        await using var fixture = await CreateFixtureAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => fixture.Service.DeleteBusAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task DeleteRouteAsync_RemovesRouteWithoutDepartures()
    {
        await using var fixture = await CreateFixtureAsync();
        var routeId = await fixture.Service.AddRouteAsync("Abidjan", "Bouaké", 120);

        await fixture.Service.DeleteRouteAsync(routeId);

        Assert.Empty(await fixture.Context.Routes.ToListAsync());
    }

    [Fact]
    public async Task DeleteRouteAsync_RejectsRouteWithDepartures()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 120);
        var departureAt = fixture.Clock.GetUtcNow().AddHours(1);
        fixture.Context.AddRange(bus, route, new Departure(
            route.Id,
            bus.Id,
            departureAt,
            departureAt.AddMinutes(route.DurationMinutes)));
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Service.DeleteRouteAsync(route.Id));
        Assert.Single(await fixture.Context.Routes.ToListAsync());
    }

    [Fact]
    public async Task DeleteRouteAsync_RejectsUnknownRoute()
    {
        await using var fixture = await CreateFixtureAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => fixture.Service.DeleteRouteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateRouteAsync_ChangesRouteWithoutDepartures()
    {
        await using var fixture = await CreateFixtureAsync();
        var routeId = await fixture.Service.AddRouteAsync("Abidjan", "Bouaké", 120);

        await fixture.Service.UpdateRouteAsync(routeId, " Abidjan ", "Yamoussoukro", 150);

        var route = await fixture.Context.Routes.SingleAsync();
        Assert.Equal("Abidjan", route.Origin);
        Assert.Equal("Yamoussoukro", route.Destination);
        Assert.Equal(150, route.DurationMinutes);
    }

    [Fact]
    public async Task UpdateRouteAsync_RejectsRouteWithDepartures()
    {
        await using var fixture = await CreateFixtureAsync();
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 120);
        var departureAt = fixture.Clock.GetUtcNow().AddHours(1);
        fixture.Context.AddRange(bus, route, new Departure(
            route.Id,
            bus.Id,
            departureAt,
            departureAt.AddMinutes(route.DurationMinutes)));
        await fixture.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.UpdateRouteAsync(route.Id, "Abidjan", "Yamoussoukro", 150));
        Assert.Equal("Bouaké", (await fixture.Context.Routes.SingleAsync()).Destination);
    }

    [Fact]
    public async Task UpdateRouteAsync_RejectsUnknownRoute()
    {
        await using var fixture = await CreateFixtureAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => fixture.Service.UpdateRouteAsync(Guid.NewGuid(), "Abidjan", "Bouaké", 120));
    }

    [Fact]
    public async Task UpdateRouteAsync_RejectsSameOriginAndDestination()
    {
        await using var fixture = await CreateFixtureAsync();
        var routeId = await fixture.Service.AddRouteAsync("Abidjan", "Bouaké", 120);

        await Assert.ThrowsAsync<ArgumentException>(
            () => fixture.Service.UpdateRouteAsync(routeId, "Abidjan", "abidjan", 120));
        Assert.Equal("Bouaké", (await fixture.Context.Routes.SingleAsync()).Destination);
    }

    private static async Task<ServiceFixture> CreateFixtureAsync(UserRole role = UserRole.Administrator)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var session = new UserSessionService(clock);
        session.Start(new AuthenticationResult(true, Guid.NewGuid(), "admin", role));
        var authorization = new AuthorizationService(session);
        return new ServiceFixture(connection, context, clock, session, new FleetManagementService(context, authorization, clock));
    }

    private sealed class ServiceFixture(
        SqliteConnection connection,
        IsshinDbContext context,
        FixedTimeProvider clock,
        UserSessionService session,
        FleetManagementService service) : IAsyncDisposable
    {
        public IsshinDbContext Context { get; } = context;
        public FixedTimeProvider Clock { get; } = clock;
        public UserSessionService Session { get; } = session;
        public FleetManagementService Service { get; } = service;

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
