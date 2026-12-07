namespace IsshinAsshina.Core.Domain;

public sealed record DepartureManifestItem(
    Guid DepartureId,
    string RouteDisplayName,
    DateTimeOffset DepartureAt,
    string BusRegistration,
    string SeatNumber,
    string PassengerName,
    string TravelClassName,
    ReservationStatus Status);
