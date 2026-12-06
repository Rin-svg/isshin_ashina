using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Core.Services;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure;

public sealed class FleetManagementService : IFleetManagementService
{
    private readonly IsshinDbContext _context;
    private readonly IAuthorizationService _authorizationService;
    private readonly TimeProvider _timeProvider;

    public FleetManagementService(
        IsshinDbContext context,
        IAuthorizationService authorizationService,
        TimeProvider timeProvider)
    {
        _context = context;
        _authorizationService = authorizationService;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<BusListItem>> GetBusesAsync(CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        return await _context.Buses.AsNoTracking()
            .OrderBy(bus => bus.Registration)
            .Select(bus => new BusListItem(
                bus.Id,
                bus.Registration,
                bus.SeatCapacity,
                bus.Status,
                bus.MaintenanceDueAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RouteListItem>> GetRoutesAsync(CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        return await _context.Routes.AsNoTracking()
            .OrderBy(route => route.Origin)
            .ThenBy(route => route.Destination)
            .Select(route => new RouteListItem(
                route.Id,
                route.Origin,
                route.Destination,
                route.DurationMinutes,
                route.OriginLatitude,
                route.OriginLongitude,
                route.DestinationLatitude,
                route.DestinationLongitude))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DepartureListItem>> GetDeparturesAsync(CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        var departures = await (
            from departure in _context.Departures.AsNoTracking()
            join bus in _context.Buses.AsNoTracking() on departure.BusId equals bus.Id
            join route in _context.Routes.AsNoTracking() on departure.RouteId equals route.Id
            select new DepartureListItem(
                departure.Id,
                bus.Id,
                bus.Registration,
                route.Id,
                route.Origin,
                route.Destination,
                departure.DepartureAt,
                departure.ArrivalAt,
                bus.SeatCapacity))
            .ToListAsync(cancellationToken);

        return departures.OrderBy(departure => departure.DepartureAt).ToArray();
    }

    public async Task<Guid> AddBusAsync(
        string registration,
        int seatCapacity,
        CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        var bus = new Bus(registration, seatCapacity);
        _context.Buses.Add(bus);
        await _context.SaveChangesAsync(cancellationToken);
        return bus.Id;
    }

    public async Task SetBusStatusAsync(
        Guid busId,
        BusStatus status,
        CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        var bus = await _context.Buses.SingleOrDefaultAsync(candidate => candidate.Id == busId, cancellationToken)
            ?? throw new KeyNotFoundException("Le bus demandé n'existe pas.");
        var hasFutureDeparture = status != BusStatus.Available
            && (await _context.Departures
                .Where(departure => departure.BusId == busId)
                .Select(departure => departure.DepartureAt)
                .ToListAsync(cancellationToken))
            .Any(departureAt => departureAt > _timeProvider.GetUtcNow());
        if (hasFutureDeparture)
        {
            throw new InvalidOperationException("Impossible de rendre indisponible un bus affecté à un départ futur.");
        }

        bus.SetStatus(status);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task SetBusMaintenanceDueAsync(
        Guid busId,
        DateTimeOffset? maintenanceDueAtUtc,
        CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        var bus = await _context.Buses.SingleOrDefaultAsync(candidate => candidate.Id == busId, cancellationToken)
            ?? throw new KeyNotFoundException("Le bus demandé n'existe pas.");
        bus.SetMaintenanceDueAt(maintenanceDueAtUtc);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteBusAsync(
        Guid busId,
        CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        var bus = await _context.Buses.SingleOrDefaultAsync(candidate => candidate.Id == busId, cancellationToken)
            ?? throw new KeyNotFoundException("Le bus demandé n'existe pas.");
        var hasDepartures = await _context.Departures
            .AnyAsync(departure => departure.BusId == busId, cancellationToken);
        if (hasDepartures)
        {
            throw new InvalidOperationException("Impossible de supprimer un bus qui a des départs planifiés ou passés.");
        }

        _context.Buses.Remove(bus);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> AddRouteAsync(
        string origin,
        string destination,
        int durationMinutes,
        CancellationToken cancellationToken = default,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null)
    {
        RequireAdministrator();
        var route = new Route(
            origin,
            destination,
            durationMinutes,
            originLatitude,
            originLongitude,
            destinationLatitude,
            destinationLongitude);
        _context.Routes.Add(route);
        await _context.SaveChangesAsync(cancellationToken);
        return route.Id;
    }
        public async Task UpdateRouteAsync(
        Guid routeId,
        string origin,
        string destination,
        int durationMinutes,
        CancellationToken cancellationToken = default,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null)
    {
        RequireAdministrator();
        var route = await _context.Routes.SingleOrDefaultAsync(candidate => candidate.Id == routeId, cancellationToken)
            ?? throw new KeyNotFoundException("Le trajet demandé n'existe pas.");
        var hasDepartures = await _context.Departures
            .AnyAsync(departure => departure.RouteId == routeId, cancellationToken);
        if (hasDepartures)
        {
            throw new InvalidOperationException("Impossible de modifier un trajet qui a des départs planifiés ou passés.");
        }

        route.Update(
            origin,
            destination,
            durationMinutes,
            originLatitude,
            originLongitude,
            destinationLatitude,
            destinationLongitude);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        var route = await _context.Routes.SingleOrDefaultAsync(candidate => candidate.Id == routeId, cancellationToken)
            ?? throw new KeyNotFoundException("Le trajet demandé n'existe pas.");
        var hasDepartures = await _context.Departures
            .AnyAsync(departure => departure.RouteId == routeId, cancellationToken);
        if (hasDepartures)
        {
            throw new InvalidOperationException("Impossible de supprimer un trajet qui a des départs planifiés ou passés.");
        }

        _context.Routes.Remove(route);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> ScheduleDepartureAsync(
        Guid routeId,
        Guid busId,
        DateTimeOffset departureAt,
        CancellationToken cancellationToken = default)
    {
        RequireAdministrator();
        if (departureAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("L'horaire doit être fourni en UTC.", nameof(departureAt));
        }

        if (departureAt <= _timeProvider.GetUtcNow())
        {
            throw new ArgumentOutOfRangeException(nameof(departureAt), "Le départ doit être planifié dans le futur.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var bus = await _context.Buses.SingleOrDefaultAsync(candidate => candidate.Id == busId, cancellationToken)
            ?? throw new KeyNotFoundException("Le bus demandé n'existe pas.");
        var route = await _context.Routes.SingleOrDefaultAsync(candidate => candidate.Id == routeId, cancellationToken)
            ?? throw new KeyNotFoundException("Le trajet demandé n'existe pas.");

        if (bus.Status != BusStatus.Available)
        {
            throw new InvalidOperationException("Un bus en maintenance ou hors service ne peut pas être affecté.");
        }

        var arrivalAt = departureAt.AddMinutes(route.DurationMinutes);
        var candidate = new Departure(route.Id, bus.Id, departureAt, arrivalAt);
        var existingDepartures = await _context.Departures
            .Where(departure => departure.BusId == bus.Id)
            .ToListAsync(cancellationToken);

        if (ScheduleValidator.HasBusConflict(candidate, existingDepartures))
        {
            throw new InvalidOperationException("Le bus est déjà affecté à un départ sur cette plage horaire.");
        }

        _context.Departures.Add(candidate);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return candidate.Id;
    }

    private void RequireAdministrator()
    {
        _authorizationService.RequireRole(UserRole.Administrator);
    }
}
