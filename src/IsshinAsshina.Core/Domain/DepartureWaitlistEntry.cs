namespace IsshinAsshina.Core.Domain;

public sealed class DepartureWaitlistEntry
{
    private DepartureWaitlistEntry()
    {
    }

    public DepartureWaitlistEntry(
        Guid departureId,
        string passengerName,
        DateTimeOffset createdAtUtc,
        string travelClassName,
        decimal fareAmount,
        TicketCategory ticketCategory,
        int includedBaggageKg)
    {
        if (departureId == Guid.Empty)
        {
            throw new ArgumentException("Un départ doit être sélectionné.", nameof(departureId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passengerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(travelClassName);
        if (createdAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date doit être fournie en UTC.", nameof(createdAtUtc));
        }

        if (fareAmount < 0 || includedBaggageKg is < 0 or > 100 || !Enum.IsDefined(ticketCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(fareAmount));
        }

        var normalizedName = passengerName.Trim();
        if (normalizedName.Length > 150)
        {
            throw new ArgumentOutOfRangeException(nameof(passengerName));
        }

        Id = Guid.NewGuid();
        DepartureId = departureId;
        PassengerName = normalizedName;
        CreatedAtUtc = createdAtUtc;
        TravelClassName = travelClassName.Trim();
        FareAmount = decimal.Round(fareAmount, 2, MidpointRounding.AwayFromZero);
        TicketCategory = ticketCategory;
        IncludedBaggageKg = includedBaggageKg;
    }

    public Guid Id { get; private set; }
    public Guid DepartureId { get; private set; }
    public string PassengerName { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public string TravelClassName { get; private set; } = string.Empty;
    public decimal FareAmount { get; private set; }
    public TicketCategory TicketCategory { get; private set; }
    public int IncludedBaggageKg { get; private set; }
    public Guid? PromotedReservationId { get; private set; }
    public DateTimeOffset? PromotedAtUtc { get; private set; }

    public void MarkPromoted(Guid reservationId, DateTimeOffset promotedAtUtc)
    {
        if (PromotedReservationId is not null)
        {
            throw new InvalidOperationException("Cette inscription a déjà reçu une place.");
        }

        if (reservationId == Guid.Empty || promotedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La réservation et la date de promotion doivent être valides.");
        }

        PromotedReservationId = reservationId;
        PromotedAtUtc = promotedAtUtc;
    }
}
