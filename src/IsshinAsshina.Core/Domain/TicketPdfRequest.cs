namespace IsshinAsshina.Core.Domain;

public sealed record TicketPdfRequest(
    Guid ReservationId,
    string PassengerName,
    string Origin,
    string Destination,
    string BusRegistration,
    string SeatNumber,
    DateTimeOffset DepartureAt,
    DateTimeOffset ArrivalAt,
    decimal Fare,
    string TicketNumber,
    string TicketClass = "Standard",
    int IncludedBaggageKg = 0);
