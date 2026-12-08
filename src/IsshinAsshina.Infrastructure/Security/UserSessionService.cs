using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class UserSessionService : IUserSessionService
{
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan AbsoluteTimeout = TimeSpan.FromHours(8);
    private readonly object _sync = new();
    private readonly TimeProvider _timeProvider;
    private UserSession? _current;

    public UserSessionService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public UserSession? Current
    {
        get
        {
            lock (_sync)
            {
                ExpireIfIdle(_timeProvider.GetUtcNow());
                return _current;
            }
        }
    }

    public void Start(AuthenticationResult authenticationResult)
    {
        ArgumentNullException.ThrowIfNull(authenticationResult);
        if (!authenticationResult.IsAuthenticated
            || authenticationResult.UserId is not { } userId
            || string.IsNullOrWhiteSpace(authenticationResult.Username)
            || authenticationResult.Role is not { } role
            || !Enum.IsDefined(role))
        {
            throw new ArgumentException("Une authentification valide est requise pour ouvrir une session.", nameof(authenticationResult));
        }

        lock (_sync)
        {
            var now = _timeProvider.GetUtcNow();
            _current = new UserSession(
                userId,
                authenticationResult.Username,
                role,
                now,
                now,
                now.Add(IdleTimeout),
                now.Add(AbsoluteTimeout));
        }
    }

    public void RecordActivity()
    {
        lock (_sync)
        {
            var now = _timeProvider.GetUtcNow();
            ExpireIfIdle(now);
            if (_current is { } current)
            {
                _current = current with { LastActivityAt = now, ExpiresAt = now.Add(IdleTimeout) };
            }
        }
    }

    public void End()
    {
        lock (_sync)
        {
            _current = null;
        }
    }

    public void RevokeUserSessions(Guid userId)
    {
        lock (_sync)
        {
            if (_current?.UserId == userId)
            {
                _current = null;
            }
        }
    }

    private void ExpireIfIdle(DateTimeOffset now)
    {
        if (_current is { } current
            && (now >= current.ExpiresAt || now >= current.AbsoluteExpiresAt))
        {
            _current = null;
        }
    }
}
