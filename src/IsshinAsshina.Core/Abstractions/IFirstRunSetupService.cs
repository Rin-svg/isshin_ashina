namespace IsshinAsshina.Core.Abstractions;

public interface IFirstRunSetupService
{
    Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken = default);

    Task<bool> CreateInitialAdministratorAsync(
        string username,
        string password,
        string email,
        CancellationToken cancellationToken = default);
}
