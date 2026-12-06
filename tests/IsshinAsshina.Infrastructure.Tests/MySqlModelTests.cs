using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class MySqlModelTests
{
    [Fact]
    public void ReservationIndex_UsesNullableGeneratedSeatKeyForCancelledReservations()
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
        Assert.Contains(
            "CASE WHEN `Status` = 3 THEN NULL ELSE 1 END",
            reservation.FindProperty("ActiveSeatKey")!.GetComputedColumnSql(),
            StringComparison.Ordinal);
    }
}
