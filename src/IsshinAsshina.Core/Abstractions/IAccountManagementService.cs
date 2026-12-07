using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IAccountManagementService
{
    Task<bool> CreateAsync(
        string username,
        string password,
        string email,
        UserRole role,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateCurrentEmailAsync(
        string email,
        CancellationToken cancellationToken = default);
}
