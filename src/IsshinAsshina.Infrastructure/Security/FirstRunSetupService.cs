using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Invoices;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class FirstRunSetupService : IFirstRunSetupService
{
    private const int MinimumPasswordLength = 12;
    private const int MaximumUsernameLength = 100;
    private static readonly SemaphoreSlim SetupLock = new(1, 1);
    private readonly IsshinDbContext _context;
    private readonly IUserPasswordHasher _passwordHasher;

    public FirstRunSetupService(IsshinDbContext context, IUserPasswordHasher passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken = default) =>
        !await _context.Users.AnyAsync(cancellationToken);

    public async Task<bool> CreateInitialAdministratorAsync(
        string username,
        string password,
        string email,
        CancellationToken cancellationToken = default)
    {
        ValidateCredentials(username, password, email, out var normalizedUsername, out var normalizedEmail);

        await SetupLock.WaitAsync(cancellationToken);
        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            if (await _context.Users.AnyAsync(cancellationToken))
            {
                return false;
            }

            var user = new UserAccount(
                normalizedUsername,
                _passwordHasher.Hash(password),
                UserRole.Administrator,
                normalizedEmail);
            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        finally
        {
            SetupLock.Release();
        }
    }

    private static void ValidateCredentials(
        string username,
        string password,
        string email,
        out string normalizedUsername,
        out string normalizedEmail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentNullException.ThrowIfNull(password);

        normalizedUsername = username.Trim();
        if (normalizedUsername.Length is 0 or > MaximumUsernameLength)
        {
            throw new ArgumentOutOfRangeException(nameof(username), "Le nom d'utilisateur doit contenir entre 1 et 100 caractères.");
        }

        if (password.Length < MinimumPasswordLength || Encoding.UTF8.GetByteCount(password) > 1024)
        {
            throw new ArgumentOutOfRangeException(
                nameof(password),
                "Le mot de passe doit contenir au moins 12 caractères et au maximum 1024 octets UTF-8.");
        }

        normalizedEmail = InvoiceEmailService.ParseEmailAddress(email, nameof(email));
    }
}
