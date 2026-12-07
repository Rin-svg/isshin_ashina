using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface ITravelClassManagementService
{
    Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesAsync(
        CancellationToken cancellationToken = default);

    Task<Guid> AddTravelClassAsync(
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null);

    Task UpdateTravelClassAsync(
        Guid travelClassId,
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null);

    Task DeleteTravelClassAsync(
        Guid travelClassId,
        CancellationToken cancellationToken = default);
}
