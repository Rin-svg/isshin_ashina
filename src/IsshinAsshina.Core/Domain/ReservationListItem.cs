namespace IsshinAsshina.Core.Domain;

public sealed record ReservationListItem(
    Guid Id,
    Guid DepartureId,
    string SeatNumber,
    string PassengerName,
    ReservationStatus Status,
    DateTimeOffset CreatedAt);
