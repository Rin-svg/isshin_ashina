using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure;

public sealed class ReservationService : IReservationService
{
    private readonly IsshinDbContext _context;
    private readonly IUserSessionService _sessionService;
    private readonly TimeProvider _timeProvider;

    public ReservationService(
        IsshinDbContext context,
        IUserSessionService sessionService,
        TimeProvider timeProvider)
    {
        _context = context;
        _sessionService = sessionService;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<DepartureListItem>> GetDeparturesAsync(
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier, UserRole.Controller);
        return await (
            from departure in _context.Departures.AsNoTracking()
            join bus in _context.Buses.AsNoTracking() on departure.BusId equals bus.Id
            join route in _context.Routes.AsNoTracking() on departure.RouteId equals route.Id
            orderby departure.DepartureAt
            select new DepartureListItem(
                departure.Id,
                bus.Id,
                bus.Registration,
                route.Id,
                route.Origin,
                route.Destination,
                departure.DepartureAt,
                departure.ArrivalAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetAvailableSeatNumbersAsync(
        Guid departureId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        var departure = await GetDepartureAsync(departureId, cancellationToken);
        var bus = await _context.Buses
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == departure.BusId, cancellationToken);

        var occupiedSeats = await _context.Reservations
            .AsNoTracking()
            .Where(reservation =>
                reservation.DepartureId == departureId &&
                reservation.Status != ReservationStatus.Cancelled)
            .Select(reservation => reservation.SeatNumber)
            .ToListAsync(cancellationToken);

        var occupied = occupiedSeats.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(1, bus.SeatCapacity)
            .Select(index => $"A{index:D2}")
            .Where(seatNumber => !occupied.Contains(seatNumber))
            .ToList();
    }

    public async Task<IReadOnlyList<ReservationListItem>> GetReservationsAsync(
        Guid departureId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier, UserRole.Controller);
        await GetDepartureAsync(departureId, cancellationToken);

        return await _context.Reservations
            .AsNoTracking()
            .Where(reservation => reservation.DepartureId == departureId)
            .OrderBy(reservation => reservation.SeatNumber)
            .Select(reservation => new ReservationListItem(
                reservation.Id,
                reservation.DepartureId,
                reservation.SeatNumber,
                reservation.PassengerName,
                reservation.Status,
                reservation.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var departure = await GetDepartureAsync(departureId, cancellationToken);
        if (departure.DepartureAt <= _timeProvider.GetUtcNow())
        {
            throw new InvalidOperationException("Ce départ n'est plus vendable.");
        }

        var bus = await _context.Buses
            .SingleAsync(candidate => candidate.Id == departure.BusId, cancellationToken);
        if (bus.Status != BusStatus.Available)
        {
            throw new InvalidOperationException("Le bus affecté à ce départ n'est pas disponible.");
        }

        var normalizedSeatNumber = NormalizeSeatNumber(seatNumber);
        var seatIndex = ParseSeatIndex(normalizedSeatNumber);
        if (seatIndex < 1 || seatIndex > bus.SeatCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(seatNumber),
                $"Le siège doit être compris entre A01 et A{bus.SeatCapacity:D2}.");
        }

        var alreadyReserved = await _context.Reservations
            .AsNoTracking()
            .AnyAsync(reservation =>
                reservation.DepartureId == departureId &&
                reservation.SeatNumber == normalizedSeatNumber &&
                reservation.Status != ReservationStatus.Cancelled,
                cancellationToken);
        if (alreadyReserved)
        {
            throw new InvalidOperationException("Ce siège vient d'être réservé.");
        }

        var reservation = new Reservation(
            departureId,
            normalizedSeatNumber,
            passengerName,
            _timeProvider.GetUtcNow());
        _context.Reservations.Add(reservation);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new InvalidOperationException(
                "Ce siège vient d'être réservé.",
                exception);
        }

        return reservation.Id;
    }

    public async Task MarkPaidAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        var reservation = await GetReservationAsync(reservationId, cancellationToken);
        reservation.MarkPaid();
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task CancelAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        var reservation = await GetReservationAsync(reservationId, cancellationToken);
        var departure = await GetDepartureAsync(reservation.DepartureId, cancellationToken);
        if (departure.DepartureAt <= _timeProvider.GetUtcNow())
        {
            throw new InvalidOperationException("Une réservation ne peut plus être annulée après le départ.");
        }

        reservation.Cancel();
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkBoardedAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Controller);
        var reservation = await GetReservationAsync(reservationId, cancellationToken);
        reservation.MarkBoarded();
        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<Departure> GetDepartureAsync(
        Guid departureId,
        CancellationToken cancellationToken)
    {
        return await _context.Departures
            .SingleOrDefaultAsync(departure => departure.Id == departureId, cancellationToken)
            ?? throw new KeyNotFoundException("Le départ demandé n'existe pas.");
    }

    private async Task<Reservation> GetReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        return await _context.Reservations
            .SingleOrDefaultAsync(reservation => reservation.Id == reservationId, cancellationToken)
            ?? throw new KeyNotFoundException("La réservation demandée n'existe pas.");
    }

    private void RequireRole(params UserRole[] allowedRoles)
    {
        var role = _sessionService.Current?.Role;
        if (role is null || !allowedRoles.Contains(role.Value))
        {
            throw new UnauthorizedAccessException("Cette opération n'est pas autorisée pour votre rôle.");
        }
    }

    private static string NormalizeSeatNumber(string seatNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(seatNumber);
        var normalized = seatNumber.Trim().ToUpperInvariant();
        if (normalized.Length is < 2 or > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(seatNumber));
        }

        return normalized;
    }

    private static int ParseSeatIndex(string seatNumber)
    {
        if (!seatNumber.StartsWith('A') ||
            !int.TryParse(seatNumber[1..], out var seatIndex))
        {
            return -1;
        }

        return seatIndex;
    }
}
