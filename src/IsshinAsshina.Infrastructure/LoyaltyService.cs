using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure;

public sealed class LoyaltyService(
    IsshinDbContext context,
    IAuthorizationService authorizationService) : ILoyaltyService
{
    public async Task<PassengerLoyaltyProfile> GetProfileAsync(
        string passengerName,
        CancellationToken cancellationToken = default)
    {
        authorizationService.RequireRole(UserRole.Administrator, UserRole.Cashier);
        ArgumentException.ThrowIfNullOrWhiteSpace(passengerName);
        var normalizedName = passengerName.Trim();
        if (normalizedName.Length > 150)
        {
            throw new ArgumentOutOfRangeException(nameof(passengerName));
        }

        var eligibleReservations = await context.Reservations
            .AsNoTracking()
            .Where(reservation =>
                reservation.Status == ReservationStatus.Paid
                || reservation.Status == ReservationStatus.Boarded)
            .ToListAsync(cancellationToken);
        var eligibleSales = eligibleReservations
            .Where(reservation => string.Equals(
                reservation.PassengerName,
                normalizedName,
                StringComparison.OrdinalIgnoreCase))
            .Select(reservation => reservation.FareAmount)
            .ToArray();
        var points = eligibleSales.Sum(fare => (int)decimal.Floor(fare / 1000m));
        var (tier, discount) = points switch
        {
            >= 500 => ("Or", 10),
            >= 100 => ("Argent", 5),
            _ => ("Bronze", 0)
        };

        return new PassengerLoyaltyProfile(points, tier, discount, eligibleSales.Length);
    }
}
