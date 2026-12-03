using System.Security.Cryptography;
using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class AuthService : IAuthService
{
    private const int MaximumUsernameLength = 100;
    private const int MaximumPasswordBytes = 1024;
    private static readonly Lazy<string> DummyPasswordHash = new(
        () => new Pbkdf2PasswordHasher().Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
    private readonly IsshinDbContext _context;
    private readonly IAuditTrail _auditTrail;
    private readonly string _dummyPasswordHash;
    private readonly IUserPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;

    public AuthService(
        IsshinDbContext context,
        IUserPasswordHasher passwordHasher,
        TimeProvider timeProvider,
        IAuditTrail auditTrail)
    {
        _context = context;
        _auditTrail = auditTrail;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
        _dummyPasswordHash = DummyPasswordHash.Value;
    }

    public async Task<AuthenticationResult> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        if (username.Length is 0 or > MaximumUsernameLength
            || Encoding.UTF8.GetByteCount(password) is 0 or > MaximumPasswordBytes)
        {
            _passwordHasher.Verify(password, _dummyPasswordHash);
            return AuthenticationResult.Failed;
        }

        var normalizedUsername = username.Trim();
        if (normalizedUsername.Length == 0)
        {
            _passwordHasher.Verify(password, _dummyPasswordHash);
            return AuthenticationResult.Failed;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var user = await _context.Users.SingleOrDefaultAsync(
            candidate => candidate.Username == normalizedUsername,
            cancellationToken);

        if (user is null)
        {
            _passwordHasher.Verify(password, _dummyPasswordHash);
            await _auditTrail.AppendAsync(
                "auth.login.failed",
                "UserAccount",
                "unknown",
                cancellationToken: cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AuthenticationResult.Failed;
        }

        var passwordMatches = _passwordHasher.Verify(password, user.PasswordHash);
        var now = _timeProvider.GetUtcNow();
        if (!user.IsActive || user.IsLockedAt(now))
        {
            await _auditTrail.AppendAsync(
                "auth.login.failed",
                "UserAccount",
                user.Id.ToString("N"),
                cancellationToken: cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AuthenticationResult.Failed;
        }

        if (!passwordMatches)
        {
            user.RecordFailedLogin(now);
            await _auditTrail.AppendAsync(
                "auth.login.failed",
                "UserAccount",
                user.Id.ToString("N"),
                cancellationToken: cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AuthenticationResult.Failed;
        }

        user.ResetFailedLogins();
        await _auditTrail.AppendAsync(
            "auth.login.succeeded",
            "UserAccount",
            user.Id.ToString("N"),
            user.Id,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AuthenticationResult.Authenticated(user);
    }
}
