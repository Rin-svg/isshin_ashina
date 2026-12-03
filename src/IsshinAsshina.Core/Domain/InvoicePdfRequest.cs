namespace IsshinAsshina.Core.Domain;

public sealed record InvoicePdfRequest(
    string InvoiceNumber,
    DateTimeOffset IssuedAtUtc,
    string PassengerName,
    string Origin,
    string Destination,
    string BusRegistration,
    string SeatNumber,
    string TravelClassName,
    TicketCategory TicketCategory,
    int IncludedBaggageKg,
    decimal Amount);
