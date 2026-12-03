using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class UserSessionServiceTests
{
    [Fact]
    public void Start_RejectsFailedAuthentication()
    {
        var service = new UserSessionService(new FixedTimeProvider(StartTime));

        Assert.Throws<ArgumentException>(() => service.Start(AuthenticationResult.Failed));
        Assert.Null(service.Current);
    }

    [Fact]
    public void Current_ExpiresAfterTwentyMinutesWithoutActivity()
    {
        var clock = new FixedTimeProvider(StartTime);
        var service = new UserSessionService(clock);
        service.Start(CreateAuthenticatedResult());

        clock.Advance(TimeSpan.FromMinutes(20));

        Assert.Null(service.Current);
    }

    [Fact]
    public void RecordActivity_RenewsIdleTimeout()
    {
        var clock = new FixedTimeProvider(StartTime);
        var service = new UserSessionService(clock);
        service.Start(CreateAuthenticatedResult());
        clock.Advance(TimeSpan.FromMinutes(19));
        service.RecordActivity();
        clock.Advance(TimeSpan.FromMinutes(19));

        Assert.NotNull(service.Current);

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Null(service.Current);
    }

    [Fact]
    public void End_ClosesCurrentSession()
    {
        var service = new UserSessionService(new FixedTimeProvider(StartTime));
        service.Start(CreateAuthenticatedResult());

        service.End();

        Assert.Null(service.Current);
    }

    [Fact]
    public void RecordActivity_DoesNotExtendAbsoluteEightHourTimeout()
    {
        var clock = new FixedTimeProvider(StartTime);
        var service = new UserSessionService(clock);
        service.Start(CreateAuthenticatedResult());

        for (var interval = 0; interval < 25; interval++)
        {
            clock.Advance(TimeSpan.FromMinutes(19));
            service.RecordActivity();
        }

        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Null(service.Current);
    }

    private static readonly DateTimeOffset StartTime =
        new(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private static AuthenticationResult CreateAuthenticatedResult() =>
        new(true, Guid.NewGuid(), "admin", UserRole.Administrator);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }
}
