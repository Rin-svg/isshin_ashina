using IsshinAsshina.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IsshinDbContext context)
{
    private static readonly (string Registration, int Capacity)[] SampleBuses =
    [
        ("AA-101-AA", 50),
        ("AA-102-AA", 48),
        ("AA-103-AA", 44),
        ("AA-104-AA", 40),
        ("AA-105-AA", 36)
    ];

    private static readonly (string Name, decimal Fare)[] SampleClasses =
    [
        ("Simple", 5000m),
        ("Confort", 8500m),
        ("VIP", 12000m)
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

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        if (!await context.Buses.AnyAsync(cancellationToken))
        {
            context.Buses.AddRange(SampleBuses.Select(bus => new Bus(bus.Registration, bus.Capacity)));
        }

        if (!await context.TravelClasses.AnyAsync(cancellationToken))
        {
            context.TravelClasses.AddRange(SampleClasses.Select(travelClass =>
                new TravelClass(travelClass.Name, travelClass.Fare)));
        }

        if (!await context.Routes.AnyAsync(cancellationToken))
        {
            context.Routes.AddRange(SampleRoutes.Select(route =>
                new Route(route.Origin, route.Destination, route.DurationMinutes)));
        }

        await context.SaveChangesAsync(cancellationToken);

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

        await transaction.CommitAsync(cancellationToken);
    }
}
