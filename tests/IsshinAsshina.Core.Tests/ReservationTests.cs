using IsshinAsshina.Core.Domain;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Core.Tests;

public sealed class ReservationTests
{
    [Fact]
    public void Reservation_TransitionsFromReservedToPaidToBoarded()
    {
        var reservation = CreateReservation();

        reservation.MarkPaid();
        reservation.MarkBoarded();

        Assert.Equal(ReservationStatus.Boarded, reservation.Status);
    }

    [Fact]
    public void Reservation_CannotBoardBeforePayment()
    {
        var reservation = CreateReservation();

        Assert.Throws<InvalidOperationException>(reservation.MarkBoarded);
    }

    [Fact]
    public void Reservation_CannotBeCancelledAfterBoarding()
    {
        var reservation = CreateReservation();
        reservation.MarkPaid();
        reservation.MarkBoarded();

        Assert.Throws<InvalidOperationException>(reservation.Cancel);
    }

    [Fact]
    public void Reservation_CanBeCancelledOnlyOnce()
    {
        var reservation = CreateReservation();
        reservation.Cancel();

        Assert.Throws<InvalidOperationException>(reservation.Cancel);
    }

    private static ReservationEntity CreateReservation() => new(
        Guid.NewGuid(),
        " a01 ",
        " Voyageur ",
        new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
}
