namespace IsshinAsshina.Core.Domain;

public sealed record DepartureListItem(
    Guid Id,
    Guid BusId,
    string BusRegistration,
    Guid RouteId,
    string Origin,
    string Destination,
    DateTimeOffset DepartureAt,
    DateTimeOffset ArrivalAt,
    int SeatCapacity)
{
    public string DisplayName =>
        $"{DepartureAt.ToLocalTime():yyyy-MM-dd HH:mm} — {BusRegistration} — {Origin} → {Destination}";
}
