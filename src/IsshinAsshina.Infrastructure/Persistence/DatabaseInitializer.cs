using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IsshinDbContext context, IAuditIntegrityKey auditIntegrityKey)
{
    private static readonly (string Registration, int Capacity)[] SampleBuses =
    [
        ("AA-101-AA", 50),
        ("AA-102-AA", 48),
        ("AA-103-AA", 44),
        ("AA-104-AA", 40),
        ("AA-105-AA", 36)
    ];

    private static readonly (string Name, decimal Fare, TicketCategory Category, int BaggageKg)[] SampleClasses =
    [
        ("Simple", 5000m, TicketCategory.Standard, 0),
        ("Confort", 8500m, TicketCategory.Standard, 20),
        ("VIP", 12000m, TicketCategory.Vip, 30),
        ("Enfant", 2500m, TicketCategory.Child, 0),
        ("Simple sans bagage", 4500m, TicketCategory.Standard, 0),
        ("Simple avec bagage", 6000m, TicketCategory.Standard, 20)
    ];

    private static readonly (string Origin, string Destination, int DurationMinutes)[] SampleRoutes =
    [
        ("Abidjan", "Yamoussoukro", 180),
        ("Abidjan", "Bouaké", 360),
        ("Abidjan", "Daloa", 360),
        ("Yamoussoukro", "Bouaké", 180),
        ("Bouaké", "Korhogo", 240),
        ("Abidjan", "San-Pédro", 420)
    ];

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default,
        bool applyMigrations = true)
    {
        if (applyMigrations)
        {
            await context.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await context.Database.EnsureCreatedAsync(cancellationToken);
        }

        await EnsureRefundTableAsync(cancellationToken);
        await InitializeAuditIntegrityAsync(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await ProtectLegacyPassengerNamesAsync(cancellationToken);
        var isUnconfiguredDemoDatabase =
            !await context.Users.AnyAsync(cancellationToken)
            && !await context.Reservations.AnyAsync(cancellationToken);

        if (!await context.Buses.AnyAsync(cancellationToken))
        {
            context.Buses.AddRange(SampleBuses.Select(bus => new Bus(bus.Registration, bus.Capacity)));
        }

        if (!await context.TravelClasses.AnyAsync(cancellationToken))
        {
            context.TravelClasses.AddRange(SampleClasses.Select(travelClass =>
                new TravelClass(
                    travelClass.Name,
                    travelClass.Fare,
                    travelClass.Category,
                    travelClass.BaggageKg)));
        }

        if (!await context.Routes.AnyAsync(cancellationToken))
        {
            context.Routes.AddRange(SampleRoutes.Select(route =>
                new Route(route.Origin, route.Destination, route.DurationMinutes)));
        }

        await context.SaveChangesAsync(cancellationToken);
        var existingTravelClassNames = await context.TravelClasses
            .Select(travelClass => travelClass.Name)
            .ToListAsync(cancellationToken);
        var missingTicketOptions = SampleClasses
            .Where(ticketClass => !existingTravelClassNames.Contains(
                ticketClass.Name,
                StringComparer.OrdinalIgnoreCase))
            .Select(ticketClass => new TravelClass(
                ticketClass.Name,
                ticketClass.Fare,
                ticketClass.Category,
                ticketClass.BaggageKg))
            .ToArray();
        if (missingTicketOptions.Length > 0)
        {
            context.TravelClasses.AddRange(missingTicketOptions);
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.Departures.AnyAsync(cancellationToken))
        {
            var buses = await context.Buses.OrderBy(bus => bus.Registration).ToListAsync(cancellationToken);
            var routes = await context.Routes.OrderBy(route => route.Origin).ThenBy(route => route.Destination)
                .ToListAsync(cancellationToken);
            var firstDepartureDay = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(1), TimeSpan.Zero);

            for (var day = 0; day < 7; day++)
            {
                for (var busIndex = 0; busIndex < buses.Count; busIndex++)
                {
                    var route = routes[busIndex % routes.Count];
                    var departureAt = firstDepartureDay.AddDays(day).AddHours(6 + busIndex);
                    var arrivalAt = departureAt.AddMinutes(route.DurationMinutes);
                    context.Departures.Add(new Departure(route.Id, buses[busIndex].Id, departureAt, arrivalAt));
                }
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        if (isUnconfiguredDemoDatabase)
        {
            await SeedHistoricalDashboardDataAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureRefundTableAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS `ReservationRefunds` (
                    `ReservationId` char(36) NOT NULL,
                    `Amount` decimal(12,2) NOT NULL,
                    `ProcessedAtUtc` datetime(6) NOT NULL,
                    CONSTRAINT `PK_ReservationRefunds` PRIMARY KEY (`ReservationId`),
                    CONSTRAINT `CK_ReservationRefund_Amount` CHECK (`Amount` > 0)
                ) ENGINE=InnoDB;
                """,
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "ReservationRefunds" (
                    "ReservationId" TEXT NOT NULL CONSTRAINT "PK_ReservationRefunds" PRIMARY KEY,
                    "Amount" TEXT NOT NULL,
                    "ProcessedAtUtc" TEXT NOT NULL,
                    CONSTRAINT "CK_ReservationRefund_Amount" CHECK ("Amount" > 0)
                );
                """,
                cancellationToken);
            return;
        }

        throw new InvalidOperationException("Le fournisseur de base de données ne prend pas en charge les remboursements.");
    }

    private async Task InitializeAuditIntegrityAsync(CancellationToken cancellationToken)
    {
        var entries = await context.AuditLogEntries
            .AsNoTracking()
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken);
        var expectedPreviousHash = AuditLogEntry.GenesisHash;
        var entriesNeedingMac = new List<AuditLogEntry>();

        foreach (var entry in entries)
        {
            if (!string.Equals(entry.PreviousHash, expectedPreviousHash, StringComparison.Ordinal)
                || !entry.HasValidHash())
            {
                throw new AuditIntegrityException("La chaîne historique du journal d'audit est invalide.");
            }

            if (string.IsNullOrEmpty(entry.IntegrityMac))
            {
                if (auditIntegrityKey.IsInitialized)
                {
                    throw new AuditIntegrityException("Une signature du journal d'audit est absente.");
                }

                entriesNeedingMac.Add(entry);
            }
            else if (!auditIntegrityKey.VerifyMac(entry.EntryHash, entry.IntegrityMac))
            {
                throw new AuditIntegrityException("La signature du journal d'audit est invalide.");
            }

            expectedPreviousHash = entry.EntryHash;
        }

        if (!auditIntegrityKey.IsInitialized)
        {
            foreach (var entry in entriesNeedingMac)
            {
                context.AuditLogEntries.Attach(entry);
                entry.SetIntegrityMac(auditIntegrityKey.CreateMac(entry.EntryHash));
                context.Entry(entry).Property(item => item.IntegrityMac).IsModified = true;
            }

            await context.SaveChangesAsync(cancellationToken);
            auditIntegrityKey.MarkInitialized();
        }
    }

    private async Task ProtectLegacyPassengerNamesAsync(CancellationToken cancellationToken)
    {
        var reservations = await context.Reservations
            .ToListAsync(cancellationToken);
        var legacyReservations = reservations
            .Where(reservation => !reservation.PassengerName.StartsWith("enc:v1:", StringComparison.Ordinal))
            .ToArray();
        foreach (var reservation in legacyReservations)
        {
            context.Entry(reservation).Property(entity => entity.PassengerName).IsModified = true;
        }

        if (legacyReservations.Length > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedHistoricalDashboardDataAsync(CancellationToken cancellationToken)
    {
        var buses = await context.Buses.OrderBy(bus => bus.Registration).ToListAsync(cancellationToken);
        var routes = await context.Routes
            .OrderBy(route => route.Origin)
            .ThenBy(route => route.Destination)
            .ToListAsync(cancellationToken);
        var travelClasses = await context.TravelClasses.OrderBy(travelClass => travelClass.Name)
            .ToListAsync(cancellationToken);
        if (buses.Count == 0 || routes.Count == 0 || travelClasses.Count == 0)
        {
            return;
        }

        var today = DateTimeOffset.UtcNow.Date;
        var departureDates = await context.Departures
            .AsNoTracking()
            .Select(departure => departure.DepartureAt)
            .ToListAsync(cancellationToken);
        var historicalDataExists = departureDates.Any(departureAt => departureAt < today);
        if (historicalDataExists)
        {
            return;
        }

        var sampleDepartures = new List<(Departure Departure, int DayIndex)>();
        for (var dayIndex = 90; dayIndex >= 1; dayIndex--)
        {
            var busIndex = dayIndex % buses.Count;
            var route = routes[dayIndex % routes.Count];
            var departureAt = new DateTimeOffset(today.AddDays(-dayIndex).AddHours(12 + busIndex), TimeSpan.Zero);
            var departure = new Departure(
                route.Id,
                buses[busIndex].Id,
                departureAt,
                departureAt.AddMinutes(route.DurationMinutes));
            sampleDepartures.Add((departure, dayIndex));
            context.Departures.Add(departure);
        }

        await context.SaveChangesAsync(cancellationToken);

        foreach (var (departure, dayIndex) in sampleDepartures)
        {
            for (var ticketIndex = 0; ticketIndex < 3; ticketIndex++)
            {
                var travelClass = travelClasses[(dayIndex + ticketIndex) % travelClasses.Count];
                var reservation = new ReservationEntity(
                    departure.Id,
                    $"A{ticketIndex + 1:D2}",
                    "Passager démonstration",
                    departure.DepartureAt.AddDays(-2),
                    travelClass.Name,
                    travelClass.BaseFare);
                reservation.MarkPaid(departure.DepartureAt.AddHours(-2));
                if (ticketIndex == 2)
                {
                    reservation.Cancel();
                }

                context.Reservations.Add(reservation);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
