using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure;

public sealed class DashboardService(
    IsshinDbContext context,
    IAuthorizationService authorizationService,
    IUserSessionService sessionService,
    TimeProvider timeProvider) : IDashboardService
{
    public async Task<DashboardSnapshot> GetSnapshotAsync(
        int periodDays,
        Guid? routeId = null,
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator, UserRole.Cashier, UserRole.Controller);
        if (periodDays is < 1 or > 90)
        {
            throw new ArgumentOutOfRangeException(nameof(periodDays), "La période doit être comprise entre 1 et 90 jours.");
        }

        if (routeId.HasValue && !await context.Routes
                .AsNoTracking()
                .AnyAsync(route => route.Id == routeId.Value, cancellationToken))
        {
            throw new ArgumentException("Le trajet sélectionné n'existe pas.", nameof(routeId));
        }

        var now = timeProvider.GetUtcNow();
        var todayLocal = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local);
        var todayStart = new DateTimeOffset(todayLocal.Date, todayLocal.Offset).ToUniversalTime();
        var tomorrowStart = todayStart.AddDays(1);
        var dayAfterTomorrowStart = tomorrowStart.AddDays(1);
        var salesPeriodStart = now.AddDays(-periodDays);
        var departurePeriodEnd = now.AddDays(periodDays);

        var upcomingDeparturesQuery =
            from departure in GetDeparturesBetween(now, departurePeriodEnd, inclusiveEnd: true)
                .AsNoTracking()
            join bus in context.Buses.AsNoTracking() on departure.BusId equals bus.Id
            where !routeId.HasValue || departure.RouteId == routeId.Value
            select new
            {
                departure.Id,
                bus.SeatCapacity,
            };
        var upcomingDepartures = await upcomingDeparturesQuery.ToListAsync(cancellationToken);
        var departuresToday = await GetDeparturesBetween(todayStart, tomorrowStart, inclusiveEnd: false)
            .AsNoTracking()
            .CountAsync(departure => !routeId.HasValue || departure.RouteId == routeId.Value, cancellationToken);

        var departureIds = upcomingDepartures.Select(departure => departure.Id).ToArray();
        var activeReservationCount = departureIds.Length == 0
            ? 0
            : await context.Reservations.AsNoTracking()
                .Where(reservation =>
                    departureIds.Contains(reservation.DepartureId)
                    && reservation.Status != ReservationStatus.Cancelled)
                .CountAsync(cancellationToken);

        var salesQuery =
            from reservation in GetSalesBetween(salesPeriodStart, now)
                .AsNoTracking()
            join departure in context.Departures.AsNoTracking()
                on reservation.DepartureId equals departure.Id
            join route in context.Routes.AsNoTracking()
                on departure.RouteId equals route.Id
            where (reservation.Status == ReservationStatus.Paid
                    || reservation.Status == ReservationStatus.Boarded)
                && (!routeId.HasValue || departure.RouteId == routeId.Value)
            select new
            {
                reservation.PaidAtUtc,
                reservation.TravelClassName,
                reservation.FareAmount,
                RouteDisplayName = route.Origin + " → " + route.Destination
            };
        var sales = await salesQuery.ToListAsync(cancellationToken);
        var seats = upcomingDepartures.Sum(departure => departure.SeatCapacity);
        var occupancy = seats == 0 ? 0 : decimal.Round(activeReservationCount * 100m / seats, 1);
        var canViewRevenue = sessionService.Current?.Role is UserRole.Administrator or UserRole.Cashier;
        var revenueByDay = sales
            .GroupBy(item => DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTime(item.PaidAtUtc!.Value, TimeZoneInfo.Local).DateTime))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.FareAmount));
        var todayDate = DateOnly.FromDateTime(todayLocal.Date);

        var history = Enumerable.Range(0, periodDays)
            .Select(daysAgo => DateOnly.FromDateTime(todayLocal.Date).AddDays(-(periodDays - 1 - daysAgo)))
            .Select(date => new
            {
                Date = date,
                Revenue = revenueByDay.GetValueOrDefault(date)
            })
            .ToArray();
        var maximumRevenue = history.Max(point => point.Revenue);
        var revenueHistory = history
            .Select(point => new DashboardRevenuePoint(
                point.Date.ToString("dd/MM"),
                point.Revenue,
                maximumRevenue == 0 ? 0 : point.Revenue / maximumRevenue))
            .ToArray();
        var topClasses = sales
            .GroupBy(reservation => reservation.TravelClassName)
            .Select(group => new DashboardTravelClassSales(group.Key, group.Count()))
            .OrderByDescending(item => item.TicketsSold)
            .ThenBy(item => item.Name)
            .Take(5)
            .ToArray();
        var salesByRoute = sales
            .GroupBy(item => item.RouteDisplayName)
            .Select(group => new DashboardRouteSales(
                group.Key,
                group.Count(),
                group.Sum(item => item.FareAmount)))
            .OrderByDescending(item => item.Revenue)
            .ThenBy(item => item.RouteName)
            .ToArray();
        var cancelledReservationCount = await (
            from reservation in GetReservationsCancelledBetween(salesPeriodStart, now).AsNoTracking()
            join departure in context.Departures.AsNoTracking()
                on reservation.DepartureId equals departure.Id
            where !routeId.HasValue || departure.RouteId == routeId.Value
            select reservation.Id)
            .CountAsync(cancellationToken);
        var refundedAmounts = canViewRevenue
            ? await (
                from refund in GetRefundsBetween(salesPeriodStart, now).AsNoTracking()
                join reservation in context.Reservations.AsNoTracking()
                    on refund.ReservationId equals reservation.Id
                join departure in context.Departures.AsNoTracking()
                    on reservation.DepartureId equals departure.Id
                where !routeId.HasValue || departure.RouteId == routeId.Value
                select refund.Amount)
                .ToListAsync(cancellationToken)
            : [];
        var refundedAmount = refundedAmounts.Sum();
        var tomorrowDepartures =
            from departure in GetDeparturesBetween(tomorrowStart, dayAfterTomorrowStart, inclusiveEnd: false)
                .AsNoTracking()
            join bus in context.Buses.AsNoTracking() on departure.BusId equals bus.Id
            join route in context.Routes.AsNoTracking() on departure.RouteId equals route.Id
            where !routeId.HasValue || departure.RouteId == routeId.Value
            select new
            {
                departure.Id,
                departure.DepartureAt,
                bus.Registration,
                bus.SeatCapacity,
                route.Origin,
                route.Destination
            };
        var tomorrowDepartureRows = await tomorrowDepartures.ToListAsync(cancellationToken);
        var tomorrowDepartureIds = tomorrowDepartureRows.Select(departure => departure.Id).ToArray();
        var tomorrowReservationCounts = tomorrowDepartureIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await context.Reservations.AsNoTracking()
                .Where(reservation =>
                    tomorrowDepartureIds.Contains(reservation.DepartureId)
                    && reservation.Status != ReservationStatus.Cancelled)
                .GroupBy(reservation => reservation.DepartureId)
                .Select(group => new { DepartureId = group.Key, Count = group.Count() })
                .ToDictionaryAsync(item => item.DepartureId, item => item.Count, cancellationToken);
        var operationalAlerts = tomorrowDepartureRows
            .Select(departure =>
            {
                var reserved = tomorrowReservationCounts.GetValueOrDefault(departure.Id);
                var occupancyPercent = departure.SeatCapacity == 0
                    ? 0
                    : reserved * 100m / departure.SeatCapacity;
                return occupancyPercent < 50
                    ? new DashboardAnomaly(
                        $"Départ sous-rempli demain : {departure.Origin} → {departure.Destination}, "
                        + $"{departure.DepartureAt.ToLocalTime():HH:mm}, {departure.Registration} "
                        + $"({occupancyPercent:N0} % des places réservées).")
                    : null;
            })
            .Where(alert => alert is not null)
            .Cast<DashboardAnomaly>()
            .ToList();
        var maintenanceWindowEnd = now.AddDays(30);
        var busesDueForMaintenance = await GetBusesDueForMaintenance(now, maintenanceWindowEnd)
            .AsNoTracking()
            .Select(bus => new { bus.Registration, bus.MaintenanceDueAtUtc })
            .ToListAsync(cancellationToken);
        operationalAlerts.AddRange(busesDueForMaintenance.Select(bus =>
            new DashboardAnomaly(
                $"Maintenance à prévoir pour le bus {bus.Registration} avant "
                + $"{bus.MaintenanceDueAtUtc!.Value.ToLocalTime():dd/MM/yyyy}.")));
        var previousWeekRevenue = Enumerable.Range(1, 7)
            .Select(daysAgo => revenueByDay.GetValueOrDefault(todayDate.AddDays(-daysAgo)))
            .ToArray();
        if (canViewRevenue && periodDays >= 8 && previousWeekRevenue.Count(value => value > 0) >= 3)
        {
            operationalAlerts.AddRange(
                DetectRevenueAnomaly(revenueByDay.GetValueOrDefault(todayDate), previousWeekRevenue));
        }
        var routes = await context.Routes
            .AsNoTracking()
            .OrderBy(route => route.Origin)
            .ThenBy(route => route.Destination)
            .Select(route => new DashboardRouteFilter(
                route.Id,
                route.Origin + " → " + route.Destination))
            .ToListAsync(cancellationToken);

        return new DashboardSnapshot(
            canViewRevenue ? sales.Sum(reservation => reservation.FareAmount) - refundedAmount : null,
            departuresToday,
            upcomingDepartures.Count,
            activeReservationCount,
            occupancy,
            canViewRevenue ? revenueHistory : [],
            topClasses,
            operationalAlerts,
            [new DashboardRouteFilter(null, "Tous les trajets"), .. routes])
        {
            CancelledReservationCount = cancelledReservationCount,
            RefundedAmount = refundedAmount,
            SalesByRoute = canViewRevenue ? salesByRoute : []
        };
    }

    private IQueryable<Departure> GetDeparturesBetween(
        DateTimeOffset start,
        DateTimeOffset end,
        bool inclusiveEnd)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            return inclusiveEnd
                ? context.Departures.FromSqlInterpolated(
                    $"SELECT * FROM `Departures` WHERE `DepartureAt` >= {start} AND `DepartureAt` <= {end}")
                : context.Departures.FromSqlInterpolated(
                    $"SELECT * FROM `Departures` WHERE `DepartureAt` >= {start} AND `DepartureAt` < {end}");
        }

        return inclusiveEnd
            ? context.Departures.FromSqlInterpolated(
                $"SELECT * FROM \"Departures\" WHERE \"DepartureAt\" >= {start} AND \"DepartureAt\" <= {end}")
            : context.Departures.FromSqlInterpolated(
                $"SELECT * FROM \"Departures\" WHERE \"DepartureAt\" >= {start} AND \"DepartureAt\" < {end}");
    }

    private IQueryable<ReservationEntity> GetSalesBetween(DateTimeOffset start, DateTimeOffset end)
    {
        return context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM `Reservations` WHERE `PaidAtUtc` >= {start} AND `PaidAtUtc` <= {end}")
            : context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM \"Reservations\" WHERE \"PaidAtUtc\" >= {start} AND \"PaidAtUtc\" <= {end}");
    }

    private IQueryable<ReservationEntity> GetReservationsCancelledBetween(
        DateTimeOffset start,
        DateTimeOffset end) =>
        context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM `Reservations` WHERE `CancelledAtUtc` >= {start} AND `CancelledAtUtc` <= {end}")
            : context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM \"Reservations\" WHERE \"CancelledAtUtc\" >= {start} AND \"CancelledAtUtc\" <= {end}");

    private IQueryable<ReservationRefundTransaction> GetRefundsBetween(
        DateTimeOffset start,
        DateTimeOffset end) =>
        context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.ReservationRefundTransactions.FromSqlInterpolated(
                $"SELECT * FROM `ReservationRefundTransactions` WHERE `ProcessedAtUtc` >= {start} AND `ProcessedAtUtc` <= {end}")
            : context.ReservationRefundTransactions.FromSqlInterpolated(
                $"SELECT * FROM \"ReservationRefundTransactions\" WHERE \"ProcessedAtUtc\" >= {start} AND \"ProcessedAtUtc\" <= {end}");

    private IQueryable<Bus> GetBusesDueForMaintenance(DateTimeOffset start, DateTimeOffset end)
    {
        return context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.Buses.FromSqlInterpolated(
                $"SELECT * FROM `Buses` WHERE `MaintenanceDueAtUtc` >= {start} AND `MaintenanceDueAtUtc` <= {end}")
            : context.Buses.FromSqlInterpolated(
                $"SELECT * FROM \"Buses\" WHERE \"MaintenanceDueAtUtc\" >= {start} AND \"MaintenanceDueAtUtc\" <= {end}");
    }

    private static IReadOnlyList<DashboardAnomaly> DetectRevenueAnomaly(
        decimal todayRevenue,
        IReadOnlyList<decimal> previousWeekRevenue)
    {
        var average = previousWeekRevenue.Average();
        var variance = previousWeekRevenue.Average(value => (double)(value - average) * (double)(value - average));
        var threshold = Math.Max((decimal)(2 * Math.Sqrt(variance)), average * 0.5m);
        var deviation = todayRevenue - average;
        if (Math.Abs(deviation) <= threshold)
        {
            return [];
        }

        var direction = deviation > 0 ? "supérieurs" : "inférieurs";
        return
        [
            new DashboardAnomaly(
                $"Les revenus du jour sont inhabituellement {direction} à la moyenne des sept jours précédents.")
        ];
    }
}
