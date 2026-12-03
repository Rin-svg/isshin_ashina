using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class AuditTrailServiceTests
{
    [Fact]
    public async Task AppendAsync_ChainsEntriesAndDetectsModifiedHistory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));
        var session = new UserSessionService(clock);
        var actorId = Guid.NewGuid();
        session.Start(new AuthenticationResult(true, actorId, "admin", UserRole.Administrator));
        var auditTrail = new AuditTrailService(context, session, clock);

        await auditTrail.AppendAsync("reservation.created", "Reservation", Guid.NewGuid().ToString("N"));
        await auditTrail.AppendAsync("reservation.paid", "Reservation", Guid.NewGuid().ToString("N"));

        Assert.True(await auditTrail.VerifyIntegrityAsync());
        var entries = await context.AuditLogEntries.AsNoTracking().OrderBy(entry => entry.Id).ToArrayAsync();
        Assert.Equal(2, entries.Length);
        Assert.Equal(actorId, entries[0].ActorUserId);
        Assert.Equal(entries[0].EntryHash, entries[1].PreviousHash);

        await context.Database.ExecuteSqlRawAsync(
            "UPDATE \"AuditLogEntries\" SET \"Action\" = 'reservation.modified' WHERE \"Id\" = 1");

        Assert.False(await auditTrail.VerifyIntegrityAsync());
    }

    [Fact]
    public async Task AppendAsync_RejectsOversizedAuditFields()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var auditTrail = new AuditTrailService(
            context,
            new UserSessionService(TimeProvider.System),
            TimeProvider.System);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => auditTrail.AppendAsync(new string('a', 81), "User", "1"));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
