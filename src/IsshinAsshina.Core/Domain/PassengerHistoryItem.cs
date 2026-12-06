namespace IsshinAsshina.Core.Domain;

public sealed record PassengerHistoryItem(
    Guid ReservationId,
    string PassengerName,
    string RouteDisplayName,
    DateTimeOffset DepartureAt,
    string SeatNumber,
    ReservationStatus Status,
    decimal FareAmount,
    DateTimeOffset? PaidAtUtc,
    decimal RefundAmount,
    DateTimeOffset? RefundedAtUtc)
{
    public string DisplayName =>
        $"{DepartureAt.ToLocalTime():yyyy-MM-dd HH:mm} — {RouteDisplayName} — {SeatNumber} — "
        + $"{(RefundedAtUtc.HasValue ? "Remboursé" : Status switch
        {
            ReservationStatus.Reserved => "Réservé",
            ReservationStatus.Paid => "Payé",
            ReservationStatus.Boarded => "Embarqué",
            ReservationStatus.Cancelled => "Annulé",
            _ => "Inconnu"
        })} — {FareAmount:N0} FCFA";
}
