namespace IsshinAsshina.Core.Domain;

public sealed record DashboardSnapshot(
    decimal? Revenue,
    int DeparturesToday,
    int DepartureCount,
    int ActiveReservationCount,
    decimal OccupancyPercentage,
    IReadOnlyList<DashboardRevenuePoint> RevenueHistory,
    IReadOnlyList<DashboardTravelClassSales> TopTravelClasses,
    IReadOnlyList<DashboardAnomaly> Anomalies,
    IReadOnlyList<DashboardRouteFilter> Routes);

public sealed record DashboardRevenuePoint(string Label, decimal Revenue, decimal RelativeHeight);

public sealed record DashboardTravelClassSales(string Name, int TicketsSold);

public sealed record DashboardAnomaly(string Message);

public sealed record DashboardRouteFilter(Guid? Id, string DisplayName);
