namespace IsshinAsshina.Core.Domain;

public sealed record DepartureWaitlistItem(
    Guid Id,
    Guid DepartureId,
    string PassengerName,
    DateTimeOffset CreatedAtUtc,
    string TravelClassName,
    decimal FareAmount,
    Guid? PromotedReservationId,
    DateTimeOffset? PromotedAtUtc)
{
    public string DisplayName => PromotedReservationId is { } reservationId
        ? $"{PassengerName} — place affectée ({reservationId.ToString("N")[..8].ToUpperInvariant()})"
        : $"{PassengerName} — en attente depuis {CreatedAtUtc.ToLocalTime():dd/MM HH:mm}";
}
