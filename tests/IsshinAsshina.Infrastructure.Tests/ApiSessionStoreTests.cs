using IsshinAsshina.Core.Domain;
using IsshinAsshina.Server;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class ApiSessionStoreTests
{
    [Fact]
    public void Create_IssuesOpaqueTokenAndResolvesAuthenticatedSession()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new ApiSessionStore(new ManualTimeProvider(now));
        var userId = Guid.NewGuid();

        var token = store.Create(new AuthenticationResult(
            true,
            userId,
            "cashier",
            UserRole.Cashier));

        var session = store.Find(token);
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.NotEqual(userId.ToString(), token);
        Assert.Equal(userId, session?.UserId);
        Assert.Equal(UserRole.Cashier, session?.Role);
        Assert.Null(store.Find("invalid-token"));
    }

    [Fact]
    public void Find_ExpiresIdleSession()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var store = new ApiSessionStore(clock);
        var token = store.Create(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));

        clock.Advance(TimeSpan.FromMinutes(21));

        Assert.Null(store.Find(token));
    }

    [Fact]
    public void Find_EnforcesAbsoluteSessionLifetimeDespiteActivity()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var store = new ApiSessionStore(clock);
        var token = store.Create(new AuthenticationResult(
            true,
            Guid.NewGuid(),
            "cashier",
            UserRole.Cashier));

        for (var interval = 0; interval < 25; interval++)
        {
            clock.Advance(TimeSpan.FromMinutes(19));
            Assert.NotNull(store.Find(token));
        }

        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Null(store.Find(token));
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now += duration;
    }
}
