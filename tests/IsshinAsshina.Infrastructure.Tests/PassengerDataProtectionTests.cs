using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class PassengerDataProtectionTests
{
    [Fact]
    public async Task PassengerNames_AreEncryptedInDatabaseAndReadableThroughEntity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var reservation = await AddReservationAsync(context, "Voyageur confidentiel");

        var storedName = await context.Database
            .SqlQueryRaw<string>(
                "SELECT \"PassengerName\" AS \"Value\" FROM \"Reservations\" WHERE \"Id\" = {0}",
                reservation.Id)
            .SingleAsync();
        var loadedReservation = await context.Reservations.SingleAsync();

        Assert.StartsWith("enc:v1:", storedName, StringComparison.Ordinal);
        Assert.DoesNotContain("Voyageur confidentiel", storedName, StringComparison.Ordinal);
        Assert.Equal("Voyageur confidentiel", loadedReservation.PassengerName);
    }

    [Fact]
    public async Task DatabaseInitializer_EncryptsExistingPlaintextPassengerNames()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var reservation = await AddReservationAsync(context, "Ancien passager");
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"Reservations\" SET \"PassengerName\" = {"Ancien passager"} WHERE \"Id\" = {reservation.Id}");

        using var integrityKey = new TestAuditIntegrityKey();
        await new DatabaseInitializer(context, integrityKey).InitializeAsync();

        var storedName = await context.Database
            .SqlQueryRaw<string>(
                "SELECT \"PassengerName\" AS \"Value\" FROM \"Reservations\" WHERE \"Id\" = {0}",
                reservation.Id)
            .SingleAsync();
        context.ChangeTracker.Clear();
        var migratedReservation = await context.Reservations.SingleAsync();

        Assert.StartsWith("enc:v1:", storedName, StringComparison.Ordinal);
        Assert.Equal("Ancien passager", migratedReservation.PassengerName);
    }

    [Fact]
    public void Protector_UsesFreshNoncesAndRejectsTampering()
    {
        var protector = Assert.IsType<AesGcmPassengerDataProtector>(
            TestPassengerDataProtector.Instance);

        var first = protector.Protect("Identité");
        var second = protector.Protect("Identité");

        Assert.NotEqual(first, second);
        Assert.Equal("Identité", protector.Unprotect(first));
        var tampered = first[..^1] + (first[^1] == 'A' ? "B" : "A");
        Assert.Throws<System.Security.Cryptography.CryptographicException>(
            () => protector.Unprotect(tampered));
    }

    private static IsshinDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);

    private static async Task<ReservationEntity> AddReservationAsync(
        IsshinDbContext context,
        string passengerName)
    {
        var bus = new Bus("AA-100-AA", 40);
        var route = new Route("Abidjan", "Bouaké", 360);
        var departureAt = new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var departure = new Departure(route.Id, bus.Id, departureAt, departureAt.AddHours(6));
        var reservation = new ReservationEntity(
            departure.Id,
            "A01",
            passengerName,
            departureAt.AddDays(-1));
        context.AddRange(bus, route, departure, reservation);
        await context.SaveChangesAsync();
        return reservation;
    }
}
