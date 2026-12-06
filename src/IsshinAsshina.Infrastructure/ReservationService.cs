using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure;

public sealed class ReservationService : IReservationService
{
    private readonly IsshinDbContext _context;
    private readonly IAuthorizationService _authorizationService;
    private readonly IAuditTrail _auditTrail;
    private readonly ILoyaltyService _loyaltyService;
    private readonly ITicketSignatureService _ticketSignatureService;
    private readonly TimeProvider _timeProvider;

    public ReservationService(
        IsshinDbContext context,
        IAuthorizationService authorizationService,
        IAuditTrail auditTrail,
        ILoyaltyService loyaltyService,
        ITicketSignatureService ticketSignatureService,
        TimeProvider timeProvider)
    {
        _context = context;
        _authorizationService = authorizationService;
        _auditTrail = auditTrail;
        _loyaltyService = loyaltyService;
        _ticketSignatureService = ticketSignatureService;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<DepartureListItem>> GetDeparturesAsync(
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier, UserRole.Controller);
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
        var canViewFare = !_authorizationService.IsInRole(UserRole.Controller);
        var reservations = await _context.Reservations
            .AsNoTracking()
            .Where(reservation => reservation.DepartureId == departureId)
            .OrderBy(reservation => reservation.SeatNumber)
            .Select(reservation => new ReservationListItem(
                reservation.Id,
                reservation.DepartureId,
                reservation.SeatNumber,
                reservation.PassengerName,
                reservation.Status,
                reservation.CreatedAt,
                reservation.TravelClassName,
                canViewFare ? reservation.FareAmount : 0m,
                reservation.TicketCategory,
                reservation.IncludedBaggageKg,
                canViewFare))
            .ToListAsync(cancellationToken);
        var reservationIds = reservations.Select(reservation => reservation.Id).ToArray();
        var refunds = await _context.ReservationRefunds
            .AsNoTracking()
            .Where(refund => reservationIds.Contains(refund.ReservationId))
            .ToDictionaryAsync(refund => refund.ReservationId, cancellationToken);
        return reservations
            .Select(reservation => refunds.TryGetValue(reservation.Id, out var refund)
                ? reservation with
                {
                    RefundAmount = canViewFare ? refund.Amount : 0m,
                    RefundedAtUtc = refund.ProcessedAtUtc
                }
                : reservation)
            .ToArray();
    }

    public async Task<IReadOnlyList<PassengerHistoryItem>> SearchPassengerHistoryAsync(
        string passengerName,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        ArgumentException.ThrowIfNullOrWhiteSpace(passengerName);
        var searchTerm = passengerName.Trim();
        if (searchTerm.Length is < 2 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(passengerName),
                "La recherche doit contenir entre 2 et 100 caractères.");
        }

        var matchingReservations =
            from reservation in _context.Reservations.AsNoTracking()
            join departure in _context.Departures.AsNoTracking()
                on reservation.DepartureId equals departure.Id
            join route in _context.Routes.AsNoTracking()
                on departure.RouteId equals route.Id
            select new
            {
                reservation.Id,
                reservation.PassengerName,
                departure.DepartureAt,
                reservation.DepartureId,
                reservation.SeatNumber,
                reservation.Status,
                reservation.FareAmount,
                reservation.PaidAtUtc,
                RouteDisplayName = route.Origin + " → " + route.Destination
            };
        var candidates = await matchingReservations.ToListAsync(cancellationToken);
        var matches = candidates
            .Where(item => item.PassengerName.Contains(searchTerm, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(item => item.DepartureAt)
            .Take(100)
            .ToArray();
        var matchedIds = matches.Select(item => item.Id).ToArray();
        var refunds = await _context.ReservationRefunds
            .AsNoTracking()
            .Where(refund => matchedIds.Contains(refund.ReservationId))
            .ToDictionaryAsync(refund => refund.ReservationId, cancellationToken);

        return matches
            .Select(item =>
            {
                refunds.TryGetValue(item.Id, out var refund);
                return new PassengerHistoryItem(
                    item.Id,
                    item.PassengerName,
                    item.RouteDisplayName,
                    item.DepartureAt,
                    item.SeatNumber,
                    item.Status,
                    item.FareAmount,
                    item.PaidAtUtc,
                    refund?.Amount ?? 0m,
                    refund?.ProcessedAtUtc);
            })
            .ToArray();
    }

    public async Task<IReadOnlyList<DepartureNotification>> GetUpcomingDepartureNotificationsAsync(
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier, UserRole.Controller);
        var now = _timeProvider.GetUtcNow();
        var end = now.AddHours(24);
        var departures = await (
            from departure in _context.Departures.AsNoTracking()
            join bus in _context.Buses.AsNoTracking() on departure.BusId equals bus.Id
            join route in _context.Routes.AsNoTracking() on departure.RouteId equals route.Id
            select new
            {
                departure.Id,
                departure.DepartureAt,
                bus.Registration,
                RouteDisplayName = route.Origin + " → " + route.Destination
            }).ToListAsync(cancellationToken);
        departures = departures
            .Where(departure => departure.DepartureAt > now && departure.DepartureAt <= end)
            .OrderBy(departure => departure.DepartureAt)
            .ToList();
        var departureIds = departures.Select(departure => departure.Id).ToArray();
        var reservationCounts = new Dictionary<Guid, (int Paid, int Unpaid)>();
        if (departureIds.Length > 0)
        {
            var countRows = await _context.Reservations.AsNoTracking()
                .Where(reservation => departureIds.Contains(reservation.DepartureId))
                .GroupBy(reservation => reservation.DepartureId)
                .Select(group => new
                {
                    DepartureId = group.Key,
                    Paid = group.Count(reservation =>
                        reservation.Status == ReservationStatus.Paid
                        || reservation.Status == ReservationStatus.Boarded),
                    Unpaid = group.Count(reservation => reservation.Status == ReservationStatus.Reserved)
                })
                .ToListAsync(cancellationToken);
            foreach (var row in countRows)
            {
                reservationCounts.Add(row.DepartureId, (row.Paid, row.Unpaid));
            }
        }

        return departures
            .Select(departure =>
            {
                var counts = reservationCounts.GetValueOrDefault(departure.Id);
                return new DepartureNotification(
                    departure.Id,
                    departure.DepartureAt,
                    departure.RouteDisplayName,
                    departure.Registration,
                    counts.Paid,
                    counts.Unpaid);
            })
            .ToArray();
    }

    public async Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesForSaleAsync(
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        return await _context.TravelClasses
            .AsNoTracking()
            .OrderBy(travelClass => travelClass.Name)
            .Select(travelClass => new TravelClassListItem(
                travelClass.Id,
                travelClass.Name,
                travelClass.BaseFare,
                travelClass.Category,
                travelClass.IncludedBaggageKg))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        CancellationToken cancellationToken = default)
    {
        return await ReserveAsyncCore(
            departureId,
            seatNumber,
            passengerName,
            null,
            cancellationToken);
    }

    public async Task<Guid> ReserveAsync(
        Guid departureId,
        string seatNumber,
        string passengerName,
        Guid travelClassId,
        CancellationToken cancellationToken = default)
    {
        if (travelClassId == Guid.Empty)
        {
            throw new ArgumentException("Sélectionnez une classe de voyage.", nameof(travelClassId));
        }

        return await ReserveAsyncCore(
            departureId,
            seatNumber,
            passengerName,
            travelClassId,
            cancellationToken);
    }

    private async Task<Guid> ReserveAsyncCore(
        Guid departureId,
        string seatNumber,
        string passengerName,
        Guid? travelClassId,
        CancellationToken cancellationToken)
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

        var travelClass = travelClassId is { } selectedClassId
            ? await _context.TravelClasses
                .AsNoTracking()
                .SingleOrDefaultAsync(candidate => candidate.Id == selectedClassId, cancellationToken)
                ?? throw new KeyNotFoundException("La classe de voyage demandée n'existe pas.")
            : null;
        var fareAmount = travelClass?.BaseFare ?? 0;
        if (travelClass is not null)
        {
            var loyaltyProfile = await _loyaltyService.GetProfileAsync(passengerName, cancellationToken);
            fareAmount = decimal.Round(
                fareAmount * (100 - loyaltyProfile.NextTicketDiscountPercent) / 100m,
                2,
                MidpointRounding.AwayFromZero);
        }

        var reservation = new ReservationEntity(
            departureId,
            normalizedSeatNumber,
            passengerName,
            _timeProvider.GetUtcNow(),
            travelClass?.Name ?? "Non renseignée",
            fareAmount,
            travelClass?.Category ?? TicketCategory.Standard,
            travelClass?.IncludedBaggageKg ?? 0);
        _context.Reservations.Add(reservation);

        try
        {
            await _auditTrail.AppendAsync(
                "reservation.created",
                "Reservation",
                reservation.Id.ToString("N"),
                cancellationToken: cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException
            or SqliteException { SqliteErrorCode: 5 or 6 or 19 })
        {
            await transaction.RollbackAsync(cancellationToken);
            if (IsSeatUniquenessViolation(exception))
            {
                throw new InvalidOperationException("Ce siège vient d'être réservé.", exception);
            }

            if (exception is SqliteException { SqliteErrorCode: 5 or 6 })
            {
                throw new InvalidOperationException(
                    "Une réservation concurrente bloque l'enregistrement. Réessayez.",
                    exception);
            }

            throw new InvalidOperationException(
                "La réservation n'a pas pu être enregistrée.",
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
        reservation.MarkPaid(_timeProvider.GetUtcNow());
        await _auditTrail.AppendAsync(
            "reservation.paid",
            "Reservation",
            reservation.Id.ToString("N"),
            cancellationToken: cancellationToken);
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
        await _auditTrail.AppendAsync(
            "reservation.cancelled",
            "Reservation",
            reservation.Id.ToString("N"),
            cancellationToken: cancellationToken);
    }

    public async Task RefundAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Cashier);
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await GetReservationAsync(reservationId, cancellationToken);
        if (reservation.Status != ReservationStatus.Paid)
        {
            throw new InvalidOperationException("Seule une réservation payée et non embarquée peut être remboursée.");
        }

        if (reservation.FareAmount <= 0)
        {
            throw new InvalidOperationException("Une réservation sans montant encaissé ne peut pas être remboursée.");
        }

        var departure = await GetDepartureAsync(reservation.DepartureId, cancellationToken);
        if (departure.DepartureAt <= _timeProvider.GetUtcNow())
        {
            throw new InvalidOperationException("Un billet ne peut plus être remboursé après l'heure du départ.");
        }

        var alreadyRefunded = await _context.ReservationRefunds
            .AnyAsync(refund => refund.ReservationId == reservationId, cancellationToken);
        if (alreadyRefunded)
        {
            throw new InvalidOperationException("Cette réservation a déjà été remboursée.");
        }

        var refundedAt = _timeProvider.GetUtcNow();
        var updatedRows = await _context.Reservations
            .Where(candidate =>
                candidate.Id == reservationId
                && candidate.Status == ReservationStatus.Paid)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    candidate => candidate.Status,
                    ReservationStatus.Cancelled),
                cancellationToken);
        _context.Entry(reservation).State = EntityState.Detached;
        if (updatedRows != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new InvalidOperationException(
                "La réservation a changé d'état et ne peut plus être remboursée.");
        }

        _context.ReservationRefunds.Add(
            new ReservationRefund(reservation.Id, reservation.FareAmount, refundedAt));
        await _auditTrail.AppendAsync(
            "reservation.refunded",
            "Reservation",
            reservation.Id.ToString("N"),
            cancellationToken: cancellationToken);
        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new InvalidOperationException(
                "Le remboursement n'a pas été enregistré. Vérifiez l'état de la réservation.",
                exception);
        }
    }

    public async Task MarkBoardedAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator);
        var reservation = await GetReservationAsync(reservationId, cancellationToken);
        reservation.MarkBoarded();
        await _auditTrail.AppendAsync(
            "reservation.boarded",
            "Reservation",
            reservation.Id.ToString("N"),
            cancellationToken: cancellationToken);
    }

    public async Task<string> ValidateAndBoardTicketAsync(
        string signedTicketCode,
        CancellationToken cancellationToken = default)
    {
        RequireRole(UserRole.Administrator, UserRole.Controller);
        if (!TicketQrData.TryParseSignedPayload(
                signedTicketCode,
                out var ticket,
                out var unsignedPayload,
                out var signature)
            || ticket is null
            || !_ticketSignatureService.VerifySignature(unsignedPayload, signature))
        {
            return await RejectTicketAsync(
                "unknown",
                "Billet invalide : signature manquante ou incorrecte.",
                cancellationToken);
        }

        var reservation = await _context.Reservations
            .SingleOrDefaultAsync(candidate => candidate.Id == ticket.ReservationId, cancellationToken);
        if (reservation is null)
        {
            return await RejectTicketAsync(
                ticket.ReservationId.ToString("N"),
                "Billet invalide : réservation introuvable.",
                cancellationToken);
        }

        if (reservation.Status == ReservationStatus.Boarded)
        {
            return await RejectTicketAsync(
                reservation.Id.ToString("N"),
                "Billet déjà utilisé : ce passager a déjà été embarqué.",
                cancellationToken,
                "ticket.boarding.duplicate");
        }

        if (reservation.Status != ReservationStatus.Paid)
        {
            return await RejectTicketAsync(
                reservation.Id.ToString("N"),
                "Billet refusé : la réservation n'est pas payée ou a été annulée.",
                cancellationToken);
        }

        var expectedTicketNumber = $"ISS-{reservation.Id.ToString("N")[..12].ToUpperInvariant()}";
        var departure = await GetDepartureAsync(reservation.DepartureId, cancellationToken);
        if (!string.Equals(ticket.TicketNumber, expectedTicketNumber, StringComparison.Ordinal)
            || !string.Equals(ticket.SeatNumber, reservation.SeatNumber, StringComparison.Ordinal)
            || ticket.DepartureUtcTicks != departure.DepartureAt.UtcDateTime.Ticks)
        {
            return await RejectTicketAsync(
                reservation.Id.ToString("N"),
                "Billet invalide : les informations ne correspondent pas à la réservation.",
                cancellationToken);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        int updatedRows;
        try
        {
            updatedRows = await _context.Reservations
                .Where(candidate =>
                    candidate.Id == reservation.Id
                    && candidate.Status == ReservationStatus.Paid)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        candidate => candidate.Status,
                        ReservationStatus.Boarded),
                    cancellationToken);
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            await transaction.RollbackAsync(cancellationToken);
            return await ResolveConcurrentBoardingAsync(reservation.Id, cancellationToken);
        }

        if (updatedRows != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return await ResolveConcurrentBoardingAsync(reservation.Id, cancellationToken);
        }

        _context.Entry(reservation).State = EntityState.Detached;
        await _auditTrail.AppendAsync(
            "ticket.boarding.succeeded",
            "Reservation",
            reservation.Id.ToString("N"),
            cancellationToken: cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return "Billet valide. Embarquement confirmé.";
    }

    private async Task<string> ResolveConcurrentBoardingAsync(
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        var status = await _context.Reservations
            .AsNoTracking()
            .Where(candidate => candidate.Id == reservationId)
            .Select(candidate => (ReservationStatus?)candidate.Status)
            .SingleOrDefaultAsync(cancellationToken);

        if (status == ReservationStatus.Boarded)
        {
            return await RejectTicketAsync(
                reservationId.ToString("N"),
                "Billet déjà utilisé : ce passager a déjà été embarqué.",
                cancellationToken,
                "ticket.boarding.duplicate");
        }

        return await RejectTicketAsync(
            reservationId.ToString("N"),
            status is null or ReservationStatus.Cancelled
                ? "Billet refusé : la réservation n'est pas payée ou a été annulée."
                : "La validation est en cours. Réessayez dans quelques secondes.",
            cancellationToken);
    }

    private async Task<string> RejectTicketAsync(
        string entityId,
        string result,
        CancellationToken cancellationToken,
        string action = "ticket.boarding.rejected")
    {
        await _auditTrail.AppendAsync(
            action,
            "Ticket",
            entityId,
            cancellationToken: cancellationToken);
        return result;
    }

    private async Task<Departure> GetDepartureAsync(
        Guid departureId,
        CancellationToken cancellationToken)
    {
        return await _context.Departures
            .SingleOrDefaultAsync(departure => departure.Id == departureId, cancellationToken)
            ?? throw new KeyNotFoundException("Le départ demandé n'existe pas.");
    }

    private async Task<ReservationEntity> GetReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        return await _context.Reservations
            .SingleOrDefaultAsync(reservation => reservation.Id == reservationId, cancellationToken)
            ?? throw new KeyNotFoundException("La réservation demandée n'existe pas.");
    }

    private void RequireRole(params UserRole[] allowedRoles)
    {
        _authorizationService.RequireRole(allowedRoles);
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

    private static bool IsSeatUniquenessViolation(Exception exception)
    {
        var sqliteException = exception as SqliteException
            ?? exception.InnerException as SqliteException;
        if (sqliteException is { SqliteErrorCode: 19 }
            && sqliteException.Message.Contains(
                "Reservations.DepartureId, Reservations.SeatNumber",
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return exception is DbUpdateException
            && exception.InnerException?.Message.Contains(
                "IX_Reservations_ActiveSeat",
                StringComparison.OrdinalIgnoreCase) == true;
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
