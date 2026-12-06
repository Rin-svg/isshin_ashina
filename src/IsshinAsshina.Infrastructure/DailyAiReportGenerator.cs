using System.Globalization;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure;

public sealed class DailyAiReportGenerator(
    IsshinDbContext context,
    IAgencyAssistant assistant,
    TimeProvider timeProvider,
    ILogger<DailyAiReportGenerator> logger)
{
    public async Task<DailyAiReport?> GenerateIfMissingAsync(
        DateOnly reportDate,
        CancellationToken cancellationToken = default)
    {
        var existing = await context.DailyAiReports.AsNoTracking()
            .SingleOrDefaultAsync(report => report.ReportDate == reportDate, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        if (!await assistant.IsAvailableAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                $"Ollama avec le modèle {OllamaAgencyAssistant.RequiredModel} n'est pas disponible sur le serveur.");
        }

        var (startUtc, endUtc) = GetUtcDayRange(reportDate);
        var departures = await (
            from departure in GetDeparturesBetween(startUtc, endUtc).AsNoTracking()
            join bus in context.Buses.AsNoTracking() on departure.BusId equals bus.Id
            join route in context.Routes.AsNoTracking() on departure.RouteId equals route.Id
            select new
            {
                departure.Id,
                bus.SeatCapacity,
                RouteName = route.Origin + " → " + route.Destination
            }).ToListAsync(cancellationToken);
        var departureIds = departures.Select(departure => departure.Id).ToArray();

        var reservationRows = departureIds.Length == 0
            ? []
            : await context.Reservations.AsNoTracking()
                .Where(reservation => departureIds.Contains(reservation.DepartureId))
                .Select(reservation => new
                {
                    reservation.DepartureId,
                    reservation.Status,
                    reservation.TravelClassName
                })
                .ToListAsync(cancellationToken);
        var activeReservations = reservationRows
            .Count(reservation => reservation.Status != ReservationStatus.Cancelled);

        var sales = await (
            from reservation in GetSalesBetween(startUtc, endUtc).AsNoTracking()
            join departure in context.Departures.AsNoTracking()
                on reservation.DepartureId equals departure.Id
            join route in context.Routes.AsNoTracking()
                on departure.RouteId equals route.Id
            where reservation.Status == ReservationStatus.Paid
                || reservation.Status == ReservationStatus.Boarded
            select new
            {
                reservation.FareAmount,
                reservation.TravelClassName,
                RouteName = route.Origin + " → " + route.Destination
            }).ToListAsync(cancellationToken);
        var cancellationCount = await GetReservationsCancelledBetween(startUtc, endUtc)
            .AsNoTracking()
            .CountAsync(cancellationToken);
        var refunds = await (
            from refund in GetRefundsBetween(startUtc, endUtc).AsNoTracking()
            select refund.Amount)
            .ToListAsync(cancellationToken);
        var refundedAmount = refunds.Sum();
        var revenue = sales.Sum(sale => sale.FareAmount) - refundedAmount;
        var seatCapacity = departures.Sum(departure => departure.SeatCapacity);
        var occupancy = seatCapacity == 0
            ? 0
            : decimal.Round(activeReservations * 100m / seatCapacity, 1);
        var snapshot = new DashboardSnapshot(
            revenue,
            departures.Count,
            departures.Count,
            activeReservations,
            occupancy,
            [new DashboardRevenuePoint(reportDate.ToString("dd/MM", CultureInfo.InvariantCulture), revenue, revenue > 0 ? 1 : 0)],
            sales.GroupBy(sale => sale.TravelClassName)
                .Select(group => new DashboardTravelClassSales(group.Key, group.Count()))
                .OrderByDescending(item => item.TicketsSold)
                .ThenBy(item => item.Name, StringComparer.Ordinal)
                .Take(5)
                .ToArray(),
            [],
            departures.Select(departure => departure.RouteName)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .Select(routeName => new DashboardRouteFilter(null, routeName))
                .ToArray())
        {
            CancelledReservationCount = cancellationCount,
            RefundedAmount = refundedAmount,
            SalesByRoute = sales.GroupBy(sale => sale.RouteName)
                .Select(group => new DashboardRouteSales(
                    group.Key,
                    group.Count(),
                    group.Sum(sale => sale.FareAmount)))
                .OrderByDescending(item => item.Revenue)
                .ThenBy(item => item.RouteName, StringComparer.Ordinal)
                .ToArray()
        };
        var question = $"""
            Rédige le rapport quotidien de l'agence pour le {reportDate:dd/MM/yyyy}.
            Fais une synthèse courte en français, avec les résultats, les points d'attention
            et une recommandation uniquement si les indicateurs la justifient.
            N'invente aucun chiffre et ne mentionne aucune donnée personnelle.
            """;
        var result = await assistant.AskAsync(question, snapshot, cancellationToken);
        if (result.IsAvailable != true || string.IsNullOrWhiteSpace(result.Message))
        {
            throw new InvalidOperationException($"La génération du rapport IA a échoué : {result.Message}");
        }

        var report = new DailyAiReport(reportDate, timeProvider.GetUtcNow(), result.Message.Trim());
        context.DailyAiReports.Add(report);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Rapport IA quotidien généré pour le {ReportDate}.", reportDate);
            return report;
        }
        catch (DbUpdateException exception)
        {
            context.ChangeTracker.Clear();
            var concurrentReport = await context.DailyAiReports.AsNoTracking()
                .SingleOrDefaultAsync(item => item.ReportDate == reportDate, cancellationToken);
            if (concurrentReport is null)
            {
                throw new InvalidOperationException(
                    $"Impossible d'enregistrer le rapport IA du {reportDate:dd/MM/yyyy}.",
                    exception);
            }

            logger.LogInformation(
                "Un rapport IA quotidien a déjà été enregistré par un autre processus pour le {ReportDate}.",
                reportDate);
            return concurrentReport;
        }
    }

    private static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcDayRange(DateOnly date)
    {
        var timeZone = TimeZoneInfo.Local;
        var localStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var localEnd = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone), TimeSpan.Zero),
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localEnd, timeZone), TimeSpan.Zero));
    }

    private IQueryable<Departure> GetDeparturesBetween(DateTimeOffset start, DateTimeOffset end) =>
        context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.Departures.FromSqlInterpolated(
                $"SELECT * FROM `Departures` WHERE `DepartureAt` >= {start} AND `DepartureAt` < {end}")
            : context.Departures.FromSqlInterpolated(
                $"SELECT * FROM \"Departures\" WHERE \"DepartureAt\" >= {start} AND \"DepartureAt\" < {end}");

    private IQueryable<ReservationEntity> GetSalesBetween(DateTimeOffset start, DateTimeOffset end) =>
        context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM `Reservations` WHERE `PaidAtUtc` >= {start} AND `PaidAtUtc` < {end}")
            : context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM \"Reservations\" WHERE \"PaidAtUtc\" >= {start} AND \"PaidAtUtc\" < {end}");

    private IQueryable<ReservationEntity> GetReservationsCancelledBetween(DateTimeOffset start, DateTimeOffset end) =>
        context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM `Reservations` WHERE `CancelledAtUtc` >= {start} AND `CancelledAtUtc` < {end}")
            : context.Reservations.FromSqlInterpolated(
                $"SELECT * FROM \"Reservations\" WHERE \"CancelledAtUtc\" >= {start} AND \"CancelledAtUtc\" < {end}");

    private IQueryable<ReservationRefundTransaction> GetRefundsBetween(
        DateTimeOffset start,
        DateTimeOffset end) =>
        context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true
            ? context.ReservationRefundTransactions.FromSqlInterpolated(
                $"SELECT * FROM `ReservationRefundTransactions` WHERE `ProcessedAtUtc` >= {start} AND `ProcessedAtUtc` < {end}")
            : context.ReservationRefundTransactions.FromSqlInterpolated(
                $"SELECT * FROM \"ReservationRefundTransactions\" WHERE \"ProcessedAtUtc\" >= {start} AND \"ProcessedAtUtc\" < {end}");
}
