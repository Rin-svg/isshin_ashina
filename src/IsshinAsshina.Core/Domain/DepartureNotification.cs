namespace IsshinAsshina.Core.Domain;

public sealed record DepartureNotification(
    Guid DepartureId,
    DateTimeOffset DepartureAt,
    string RouteDisplayName,
    string BusRegistration,
    int PaidPassengers,
    int UnpaidReservations)
{
    public string DisplayName =>
        $"{DepartureAt.ToLocalTime():dd/MM HH:mm} — {RouteDisplayName} — {BusRegistration} — "
        + $"{PaidPassengers} payés, {UnpaidReservations} à régulariser";
}
