namespace IsshinAsshina.Core.Domain;

public sealed class Reservation
{
    private Reservation()
    {
    }

    public Reservation(
        Guid departureId,
        string seatNumber,
        string passengerName,
        DateTimeOffset createdAt,
        string travelClassName = "Non renseignée",
        decimal fareAmount = 0,
        TicketCategory ticketCategory = TicketCategory.Standard,
        int includedBaggageKg = 0)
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

        ArgumentException.ThrowIfNullOrWhiteSpace(travelClassName);
        if (fareAmount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fareAmount), "Le tarif ne peut pas être négatif.");
        }

        if (!Enum.IsDefined(ticketCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(ticketCategory));
        }

        if (includedBaggageKg is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(includedBaggageKg));
        }

        Id = Guid.NewGuid();
        DepartureId = departureId;
        SeatNumber = normalizedSeatNumber;
        PassengerName = normalizedPassengerName;
        CreatedAt = createdAt;
        TravelClassName = travelClassName.Trim();
        FareAmount = decimal.Round(fareAmount, 2, MidpointRounding.AwayFromZero);
        TotalPaidAmount = 0m;
        TicketCategory = ticketCategory;
        IncludedBaggageKg = includedBaggageKg;
        Status = ReservationStatus.Reserved;
    }

    public Guid Id { get; private set; }
    public Guid DepartureId { get; private set; }
    public string SeatNumber { get; private set; } = string.Empty;
    public string PassengerName { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public string TravelClassName { get; private set; } = "Non renseignée";
    public decimal FareAmount { get; private set; }
    public decimal TotalPaidAmount { get; private set; }
    public TicketCategory TicketCategory { get; private set; }
    public int IncludedBaggageKg { get; private set; }
    public DateTimeOffset? PaidAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public ReservationStatus Status { get; private set; }

    public void MarkPaid() => MarkPaid(CreatedAt);

    public void MarkPaid(DateTimeOffset paidAtUtc)
    {
        EnsureStatus(ReservationStatus.Reserved);
        if (paidAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date de paiement doit être fournie en UTC.", nameof(paidAtUtc));
        }

        Status = ReservationStatus.Paid;
        PaidAtUtc = paidAtUtc;
        TotalPaidAmount = FareAmount;
    }

    public void MarkBoarded()
    {
        EnsureStatus(ReservationStatus.Paid);
        Status = ReservationStatus.Boarded;
    }

    public void Cancel() => Cancel(CreatedAt);

    public void Cancel(DateTimeOffset cancelledAtUtc)
    {
        if (Status is ReservationStatus.Boarded or ReservationStatus.Cancelled)
        {
            throw new InvalidOperationException("Cette réservation ne peut plus être annulée.");
        }

        if (cancelledAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date d'annulation doit être fournie en UTC.", nameof(cancelledAtUtc));
        }

        Status = ReservationStatus.Cancelled;
        CancelledAtUtc = cancelledAtUtc;
    }

    private void EnsureStatus(ReservationStatus requiredStatus)
    {
        if (Status != requiredStatus)
        {
            throw new InvalidOperationException($"La réservation doit être à l'état {requiredStatus}.");
        }
    }
}
