using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class MySqlModelTests
{
    [Fact]
    public void ReservationIndex_UsesNullableSeatKeyForCancelledReservations()
    {
        var options = new DbContextOptionsBuilder<IsshinDbContext>()
            .UseMySQL("Server=localhost;Database=isshin_test;User ID=test;Password=test")
            .Options;
        using var context = new IsshinDbContext(options, TestPassengerDataProtector.Instance);

        var reservation = context.Model.FindEntityType(typeof(ReservationEntity))!;
        var index = Assert.Single(reservation.GetIndexes(), candidate =>
            candidate.GetDatabaseName() == "IX_Reservations_ActiveSeat");

        Assert.True(index.IsUnique);
        Assert.Equal(
            ["DepartureId", "SeatNumber", "ActiveSeatKey"],
            index.Properties.Select(property => property.Name));
        var activeSeatKey = reservation.FindProperty("ActiveSeatKey")!;
        Assert.True(activeSeatKey.IsNullable);
        Assert.Null(activeSeatKey.GetComputedColumnSql());
    }
}
