namespace IsshinAsshina.Core.Domain;

public sealed class Reservation
{
    private Reservation()
    {
    }

    public Reservation(Guid departureId, string seatNumber, string passengerName, DateTimeOffset createdAt)
    {
        if (departureId == Guid.Empty)
        {
            throw new ArgumentException("Un départ doit être sélectionné.", nameof(departureId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(seatNumber);
        var normalizedSeatNumber = seatNumber.Trim().ToUpperInvariant();
        if (normalizedSeatNumber.Length > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(seatNumber), "Le numéro de siège ne peut dépasser 10 caractères.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passengerName);
        var normalizedPassengerName = passengerName.Trim();
        if (normalizedPassengerName.Length > 150)
        {
            throw new ArgumentOutOfRangeException(nameof(passengerName), "Le nom du passager ne peut dépasser 150 caractères.");
        }

        if (createdAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de création doit être fournie en UTC.", nameof(createdAt));
        }

        Id = Guid.NewGuid();
        DepartureId = departureId;
        SeatNumber = normalizedSeatNumber;
        PassengerName = normalizedPassengerName;
        CreatedAt = createdAt;
        Status = ReservationStatus.Reserved;
    }

    public Guid Id { get; private set; }
    public Guid DepartureId { get; private set; }
    public string SeatNumber { get; private set; } = string.Empty;
    public string PassengerName { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public ReservationStatus Status { get; private set; }

    public void MarkPaid()
    {
        EnsureStatus(ReservationStatus.Reserved);
        Status = ReservationStatus.Paid;
    }

    public void MarkBoarded()
    {
        EnsureStatus(ReservationStatus.Paid);
        Status = ReservationStatus.Boarded;
    }

    public void Cancel()
    {
        if (Status is ReservationStatus.Boarded or ReservationStatus.Cancelled)
        {
            throw new InvalidOperationException("Cette réservation ne peut plus être annulée.");
        }

        Status = ReservationStatus.Cancelled;
    }

    private void EnsureStatus(ReservationStatus requiredStatus)
    {
        if (Status != requiredStatus)
        {
            throw new InvalidOperationException($"La réservation doit être à l'état {requiredStatus}.");
        }
    }
}
