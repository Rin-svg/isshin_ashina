using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IAccountManagementService
{
    Task<IReadOnlyList<ManagedAccount>> GetAccountsAsync(
        CancellationToken cancellationToken = default);

    Task<bool> CreateAsync(
        string username,
        string password,
        string email,
        UserRole role,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        Guid accountId,
        string username,
        string? email,
        UserRole role,
        string? password,
        CancellationToken cancellationToken = default);

    Task<bool> SetActiveAsync(
        Guid accountId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateCurrentEmailAsync(
        string email,
        CancellationToken cancellationToken = default);
}
