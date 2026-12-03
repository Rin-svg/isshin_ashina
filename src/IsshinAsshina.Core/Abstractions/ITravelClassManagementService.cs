using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface ITravelClassManagementService
{
    Task<IReadOnlyList<TravelClassListItem>> GetTravelClassesAsync(
        CancellationToken cancellationToken = default);

    Task<Guid> AddTravelClassAsync(
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default);

    Task UpdateTravelClassAsync(
        Guid travelClassId,
        string name,
        decimal baseFare,
        CancellationToken cancellationToken = default);

    Task DeleteTravelClassAsync(
        Guid travelClassId,
        CancellationToken cancellationToken = default);
}
