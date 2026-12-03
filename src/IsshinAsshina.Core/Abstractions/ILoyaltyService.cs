using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface ILoyaltyService
{
    Task<PassengerLoyaltyProfile> GetProfileAsync(
        string passengerName,
        CancellationToken cancellationToken = default);
}
