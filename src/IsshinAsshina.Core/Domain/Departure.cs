namespace IsshinAsshina.Core.Domain;

public sealed class Departure
{
    private Departure()
    {
    }

    public Departure(Guid routeId, Guid busId, DateTimeOffset departureAt, DateTimeOffset arrivalAt)
    {
        if (routeId == Guid.Empty)
        {
            throw new ArgumentException("Un trajet doit être sélectionné.", nameof(routeId));
        }

        if (busId == Guid.Empty)
        {
            throw new ArgumentException("Un bus doit être affecté.", nameof(busId));
        }

        if (departureAt.Offset != TimeSpan.Zero || arrivalAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Les horaires doivent être fournis en UTC.");
        }

        if (arrivalAt <= departureAt)
        {
            throw new ArgumentException("L'arrivée doit être postérieure au départ.", nameof(arrivalAt));
        }

        Id = Guid.NewGuid();
        RouteId = routeId;
        BusId = busId;
        DepartureAt = departureAt;
        ArrivalAt = arrivalAt;
    }

    public Guid Id { get; private set; }
    public Guid RouteId { get; private set; }
    public Guid BusId { get; private set; }
    public DateTimeOffset DepartureAt { get; private set; }
    public DateTimeOffset ArrivalAt { get; private set; }
}
