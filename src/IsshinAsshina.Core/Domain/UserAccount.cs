namespace IsshinAsshina.Core.Domain;

public sealed class UserAccount
{
    private UserAccount()
    {
    }

    public UserAccount(string username, string passwordHash, UserRole role)
        : this(username, passwordHash, role, null)
    {
    }

    public UserAccount(string username, string passwordHash, UserRole role, string? email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        var normalizedUsername = username.Trim();
        if (normalizedUsername.Length > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(username), "Le nom d'utilisateur ne peut dépasser 100 caractères.");
        }

        Id = Guid.NewGuid();
        Username = normalizedUsername;
        PasswordHash = passwordHash;
        Role = role;
        Email = email;
        IsActive = true;
    }

    public Guid Id { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTimeOffset? LockedUntilUtc { get; private set; }

    public bool IsLockedAt(DateTimeOffset now)
    {
        EnsureUtc(now, nameof(now));
        return LockedUntilUtc is { } lockedUntil && lockedUntil > now;
    }

    public void UpdateEmail(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        Email = email.Trim();
    }

    public void UpdateProfile(string username, string? email, UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        var normalizedUsername = username.Trim();
        if (normalizedUsername.Length > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(username), "Le nom d'utilisateur ne peut dépasser 100 caractères.");
        }

        Username = normalizedUsername;
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Role = role;
    }

    public void UpdatePasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
        ResetFailedLogins();
    }

    public void RecordFailedLogin(DateTimeOffset now)
    {
        EnsureUtc(now, nameof(now));
        FailedLoginCount = Math.Min(FailedLoginCount + 1, 11);

        if (FailedLoginCount >= 5)
        {
            var delayMinutes = Math.Min(60, 1 << Math.Min(FailedLoginCount - 5, 6));
            LockedUntilUtc = now.AddMinutes(delayMinutes);
        }
    }

    public void ResetFailedLogins()
    {
        FailedLoginCount = 0;
        LockedUntilUtc = null;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
        ResetFailedLogins();
    }

    private static void EnsureUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date doit être fournie en UTC.", parameterName);
        }
    }
}
