namespace IsshinAsshina.Core.Domain;

public sealed record ReservationListItem(
    Guid Id,
    Guid DepartureId,
    string SeatNumber,
    string PassengerName,
    ReservationStatus Status,
    DateTimeOffset CreatedAt,
    string TravelClassName = "Non renseignée",
    decimal FareAmount = 0)
{
    public string DisplayName =>
        $"{SeatNumber} — {PassengerName} — {TravelClassName} — {FareAmount:N0} FCFA — {GetStatusDisplayName(Status)}";

    private static string GetStatusDisplayName(ReservationStatus status) => status switch
    {
        ReservationStatus.Reserved => "Réservé",
        ReservationStatus.Paid => "Payé",
        ReservationStatus.Boarded => "Embarqué",
        ReservationStatus.Cancelled => "Annulé",
        _ => "Inconnu"
    };
}
