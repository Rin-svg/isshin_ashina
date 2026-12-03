using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task AuthenticateAsync_UsesSameFailureResultForUnknownUserAndWrongPassword()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var hasher = new Pbkdf2PasswordHasher();
        context.Users.Add(new UserAccount("caissier", hasher.Hash("correct-password"), UserRole.Cashier));
        await context.SaveChangesAsync();
        var service = CreateAuthService(context, hasher, TimeProvider.System);

        var unknownUser = await service.AuthenticateAsync("inconnu", "wrong-password");
        var wrongPassword = await service.AuthenticateAsync("caissier", "wrong-password");

        Assert.Equal(AuthenticationResult.Failed, unknownUser);
        Assert.Equal(unknownUser, wrongPassword);
        Assert.Equal(2, await context.AuditLogEntries.CountAsync());
        Assert.True(await new AuditTrailService(
            context,
            new UserSessionService(TimeProvider.System),
            TimeProvider.System,
            new TestAuditIntegrityKey()).VerifyIntegrityAsync());
    }

    [Fact]
    public async Task AuthenticateAsync_LocksProgressivelyAndResetsAfterSuccessfulLogin()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var hasher = new Pbkdf2PasswordHasher();
        context.Users.Add(new UserAccount("admin", hasher.Hash("correct-password"), UserRole.Administrator));
        await context.SaveChangesAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var service = CreateAuthService(context, hasher, clock);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            Assert.False((await service.AuthenticateAsync("admin", "wrong-password")).IsAuthenticated);
        }

        var fifthFailure = await service.AuthenticateAsync("admin", "wrong-password");
        var lockedAttempt = await service.AuthenticateAsync("admin", "correct-password");

        Assert.False(fifthFailure.IsAuthenticated);
        Assert.Equal(AuthenticationResult.Failed, lockedAttempt);
        Assert.Equal(clock.GetUtcNow().AddMinutes(1), (await context.Users.SingleAsync()).LockedUntilUtc);

        clock.Advance(TimeSpan.FromMinutes(1));
        var successfulLogin = await service.AuthenticateAsync("admin", "correct-password");

        Assert.True(successfulLogin.IsAuthenticated);
        Assert.Equal(UserRole.Administrator, successfulLogin.Role);
        Assert.Equal(0, (await context.Users.SingleAsync()).FailedLoginCount);
    }

    [Fact]
    public async Task AuthenticateAsync_DoesNotAuthenticateInactiveUsers()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var hasher = new Pbkdf2PasswordHasher();
        var user = new UserAccount("controleur", hasher.Hash("correct-password"), UserRole.Controller);
        user.Deactivate();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var service = CreateAuthService(context, hasher, TimeProvider.System);

        var result = await service.AuthenticateAsync("controleur", "correct-password");

        Assert.Equal(AuthenticationResult.Failed, result);
    }

    [Fact]
    public async Task AuthenticateAsync_IncreasesLockoutAfterEachExpiredLock()
    {
        await using var connection = await CreateDatabaseAsync();
        await using var context = CreateContext(connection);
        var hasher = new Pbkdf2PasswordHasher();
        context.Users.Add(new UserAccount("admin", hasher.Hash("correct-password"), UserRole.Administrator));
        await context.SaveChangesAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var service = CreateAuthService(context, hasher, clock);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await service.AuthenticateAsync("admin", "wrong-password");
        }

        clock.Advance(TimeSpan.FromMinutes(1));
        await service.AuthenticateAsync("admin", "wrong-password");

        Assert.Equal(clock.GetUtcNow().AddMinutes(2), (await context.Users.SingleAsync()).LockedUntilUtc);
    }

    private static async Task<SqliteConnection> CreateDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        return connection;
    }

    private static IsshinDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);

    private static AuthService CreateAuthService(
        IsshinDbContext context,
        IUserPasswordHasher hasher,
        TimeProvider timeProvider)
    {
        var session = new UserSessionService(timeProvider);
        var auditTrail = new AuditTrailService(context, session, timeProvider, new TestAuditIntegrityKey());
        return new AuthService(context, hasher, timeProvider, auditTrail);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }
}
