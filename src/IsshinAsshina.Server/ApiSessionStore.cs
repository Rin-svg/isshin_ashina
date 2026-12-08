using System.Security.Cryptography;
using System.Text;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Server;

public sealed class ApiSessionStore(TimeProvider timeProvider)
{
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan AbsoluteTimeout = TimeSpan.FromHours(8);
    private readonly object _sync = new();
    private readonly Dictionary<string, UserSession> _sessions = new(StringComparer.Ordinal);

    public string Create(AuthenticationResult result)
    {
        if (!result.IsAuthenticated
            || result.UserId is not { } userId
            || string.IsNullOrWhiteSpace(result.Username)
            || result.Role is not { } role
            || !Enum.IsDefined(role))
        {
            throw new ArgumentException("Une authentification valide est requise.", nameof(result));
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var now = timeProvider.GetUtcNow();
        lock (_sync)
        {
            foreach (var expiredKey in _sessions
                .Where(entry => now >= entry.Value.ExpiresAt || now >= entry.Value.AbsoluteExpiresAt)
                .Select(entry => entry.Key)
                .ToArray())
            {
                _sessions.Remove(expiredKey);
            }

            _sessions[Hash(token)] = new UserSession(
                userId,
                result.Username,
                role,
                now,
                now,
                now.Add(IdleTimeout),
                now.Add(AbsoluteTimeout));
        }

        return token;
    }

    public UserSession? Find(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var key = Hash(token);
        lock (_sync)
        {
            if (!_sessions.TryGetValue(key, out var session))
            {
                return null;
            }

            var now = timeProvider.GetUtcNow();
            if (now >= session.ExpiresAt || now >= session.AbsoluteExpiresAt)
            {
                _sessions.Remove(key);
                return null;
            }

            var refreshed = session with
            {
                LastActivityAt = now,
                ExpiresAt = now.Add(IdleTimeout)
            };
            _sessions[key] = refreshed;
            return refreshed;
        }
    }

    public void Revoke(string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
        {
            lock (_sync)
            {
                _sessions.Remove(Hash(token));
            }
        }
    }

    public void RevokeUser(Guid userId)
    {
        lock (_sync)
        {
            foreach (var key in _sessions
                .Where(entry => entry.Value.UserId == userId)
                .Select(entry => entry.Key)
                .ToArray())
            {
                _sessions.Remove(key);
            }
        }
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

public sealed class RequestUserSessionService(
    IHttpContextAccessor httpContextAccessor,
    ApiSessionStore sessionStore) : IUserSessionService
{
    public UserSession? Current
    {
        get
        {
            var authorization = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
            return authorization?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true
                ? sessionStore.Find(authorization[7..].Trim())
                : null;
        }
    }

    public void Start(AuthenticationResult authenticationResult) =>
        throw new NotSupportedException("Les sessions sont créées par le point de terminaison de connexion.");

    public void RecordActivity() => _ = Current;

    public void End()
    {
        var authorization = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (authorization?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true)
        {
            sessionStore.Revoke(authorization[7..].Trim());
        }
    }

    public void RevokeUserSessions(Guid userId) => sessionStore.RevokeUser(userId);
}
