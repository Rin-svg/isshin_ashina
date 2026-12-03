using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task ActiveReservationIndex_PreventsDoubleBookingAndReleasesCancelledSeat()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var (bus, route, departure) = CreateDeparture();
        context.AddRange(bus, route, departure);
        await context.SaveChangesAsync();

        context.Reservations.Add(CreateReservation(departure.Id));
        await context.SaveChangesAsync();

        context.Reservations.Add(CreateReservation(departure.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        var existingReservation = await context.Reservations.SingleAsync();
        existingReservation.Cancel();
        await context.SaveChangesAsync();

        context.Reservations.Add(CreateReservation(departure.Id));
        await context.SaveChangesAsync();

        Assert.Equal(2, await context.Reservations.CountAsync());
    }

    [Fact]
    public async Task DatabaseInitializer_CreatesExampleDataOnceWithoutCreatingDefaultUsers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        using var integrityKey = new TestAuditIntegrityKey();
        var initializer = new DatabaseInitializer(context, integrityKey);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync();

        Assert.Equal(5, await context.Buses.CountAsync());
        Assert.Equal(6, await context.TravelClasses.CountAsync());
        Assert.Contains(await context.TravelClasses.ToListAsync(),
            travelClass => travelClass.Name == "Enfant" && travelClass.Category == TicketCategory.Child);
        Assert.Contains(await context.TravelClasses.ToListAsync(),
            travelClass => travelClass.Name == "Simple avec bagage" && travelClass.IncludedBaggageKg == 20);
        Assert.Contains(await context.TravelClasses.ToListAsync(),
            travelClass => travelClass.Name == "Simple sans bagage" && travelClass.IncludedBaggageKg == 0);
        Assert.Equal(6, await context.Routes.CountAsync());
        Assert.Equal(125, await context.Departures.CountAsync());
        Assert.Equal(
            90,
            (await context.Departures.Select(departure => departure.DepartureAt).ToListAsync())
                .Count(departureAt => departureAt < DateTimeOffset.UtcNow.Date));
        Assert.Equal(270, await context.Reservations.CountAsync());
        Assert.Empty(await context.Users.ToListAsync());
    }

    private static IsshinDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);

    private static (Bus Bus, Route Route, Departure Departure) CreateDeparture()
    {
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 360);
        var start = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var departure = new Departure(route.Id, bus.Id, start, start.AddHours(6));
        return (bus, route, departure);
    }

    private static ReservationEntity CreateReservation(Guid departureId) => new(
        departureId,
        "A01",
        "Voyageur",
        new DateTimeOffset(2026, 1, 1, 7, 0, 0, TimeSpan.Zero));
}
