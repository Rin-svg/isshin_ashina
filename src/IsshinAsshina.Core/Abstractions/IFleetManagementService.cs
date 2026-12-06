using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IFleetManagementService
{
    Task<IReadOnlyList<BusListItem>> GetBusesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RouteListItem>> GetRoutesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DepartureListItem>> GetDeparturesAsync(CancellationToken cancellationToken = default);

    Task<Guid> AddBusAsync(
        string registration,
        int seatCapacity,
        CancellationToken cancellationToken = default);

    Task SetBusStatusAsync(
        Guid busId,
        BusStatus status,
        CancellationToken cancellationToken = default);

    Task SetBusMaintenanceDueAsync(
        Guid busId,
        DateTimeOffset? maintenanceDueAtUtc,
        CancellationToken cancellationToken = default);

    Task DeleteBusAsync(
        Guid busId,
        CancellationToken cancellationToken = default);

    Task<Guid> AddRouteAsync(
        string origin,
        string destination,
        int durationMinutes,
        CancellationToken cancellationToken = default,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null);
            Task UpdateRouteAsync(
        Guid routeId,
        string origin,
        string destination,
        int durationMinutes,
        CancellationToken cancellationToken = default,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null);

    Task DeleteRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default);

    Task<Guid> ScheduleDepartureAsync(
        Guid routeId,
        Guid busId,
        DateTimeOffset departureAt,
        CancellationToken cancellationToken = default);
}
