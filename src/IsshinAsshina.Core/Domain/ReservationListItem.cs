namespace IsshinAsshina.Core.Domain;

public sealed record ReservationListItem(
    Guid Id,
    Guid DepartureId,
    string SeatNumber,
    string PassengerName,
    ReservationStatus Status,
    DateTimeOffset CreatedAt)
{
    public string DisplayName => $"{SeatNumber} — {PassengerName} — {GetStatusDisplayName(Status)}";

    private static string GetStatusDisplayName(ReservationStatus status) => status switch
    {
        ReservationStatus.Reserved => "Réservé",
        ReservationStatus.Paid => "Payé",
        ReservationStatus.Boarded => "Embarqué",
        ReservationStatus.Cancelled => "Annulé",
        _ => "Inconnu"
    };
}
