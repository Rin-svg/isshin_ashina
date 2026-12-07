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
        var occurredAt = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero).AddTicks(1_234_567);
        var clock = new FixedTimeProvider(occurredAt);
        var session = new UserSessionService(clock);
        var actorId = Guid.NewGuid();
        session.Start(new AuthenticationResult(true, actorId, "admin", UserRole.Administrator));
        using var integrityKey = new TestAuditIntegrityKey();
        var auditTrail = new AuditTrailService(context, session, clock, integrityKey);

        await auditTrail.AppendAsync("reservation.created", "Reservation", Guid.NewGuid().ToString("N"));
        await auditTrail.AppendAsync("reservation.paid", "Reservation", Guid.NewGuid().ToString("N"));

        Assert.True(await auditTrail.VerifyIntegrityAsync());
        var entries = await context.AuditLogEntries.AsNoTracking().OrderBy(entry => entry.Id).ToArrayAsync();
        Assert.Equal(2, entries.Length);
        Assert.Equal(actorId, entries[0].ActorUserId);
        Assert.Equal(occurredAt.UtcDateTime.Ticks, entries[0].OccurredAtUtcTicks);
        Assert.Equal(entries[0].EntryHash, entries[1].PreviousHash);
        var recentEntries = await auditTrail.GetRecentEntriesAsync(1);
        Assert.Equal("reservation.paid", Assert.Single(recentEntries).Action);

        await context.Database.ExecuteSqlRawAsync(
            "UPDATE \"AuditLogEntries\" SET \"Action\" = 'reservation.modified' WHERE \"Id\" = 1");

        Assert.False(await auditTrail.VerifyIntegrityAsync());
    }

    [Fact]
    public async Task GetRecentEntriesAsync_RequiresAdministrator()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync();
        var session = new UserSessionService(TimeProvider.System);
        session.Start(new AuthenticationResult(true, Guid.NewGuid(), "cashier", UserRole.Cashier));
        var service = new AuditTrailService(
            context,
            session,
            TimeProvider.System,
            new TestAuditIntegrityKey());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetRecentEntriesAsync());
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
            TimeProvider.System,
            new TestAuditIntegrityKey());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => auditTrail.AppendAsync(new string('a', 81), "User", "1"));
    }

    [Fact]
    public async Task DatabaseInitializer_SignsLegacyAuditChainAndRejectsChangedSignature()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new IsshinDbContext(
            new DbContextOptionsBuilder<IsshinDbContext>().UseSqlite(connection).Options,
            TestPassengerDataProtector.Instance);
        await context.Database.MigrateAsync("20261204000000_AddAuditTrail");

        var occurredAt = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var legacyEntry = AuditLogEntry.Create(
            occurredAt,
            null,
            "reservation.created",
            "Reservation",
            "legacy-1",
            AuditLogEntry.GenesisHash);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"AuditLogEntries\" (\"OccurredAtUtc\", \"ActorUserId\", \"Action\", \"EntityType\", \"EntityId\", \"PreviousHash\", \"EntryHash\") VALUES ({occurredAt}, {null}, {legacyEntry.Action}, {legacyEntry.EntityType}, {legacyEntry.EntityId}, {legacyEntry.PreviousHash}, {legacyEntry.EntryHash})");
        await context.Database.MigrateAsync();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"AuditLogEntries\" SET \"OccurredAtUtcTicks\" = {occurredAt.UtcDateTime.Ticks} WHERE \"Id\" = 1");

        using var integrityKey = new TestAuditIntegrityKey();
        await new DatabaseInitializer(context, integrityKey).InitializeAsync();

        Assert.True(integrityKey.IsInitialized);
        Assert.True(await new AuditTrailService(
            context,
            new UserSessionService(TimeProvider.System),
            TimeProvider.System,
            integrityKey).VerifyIntegrityAsync());

        var forgedLegacyHash = AuditLogEntry.Create(
            occurredAt,
            null,
            "reservation.altered",
            "Reservation",
            "legacy-1",
            AuditLogEntry.GenesisHash).EntryHash;
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"AuditLogEntries\" SET \"Action\" = { "reservation.altered" }, \"EntryHash\" = {forgedLegacyHash}");

        await Assert.ThrowsAsync<AuditIntegrityException>(
            () => new DatabaseInitializer(context, integrityKey).InitializeAsync());

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"AuditLogEntries\" SET \"Action\" = {legacyEntry.Action}, \"EntryHash\" = {legacyEntry.EntryHash}, \"IntegrityMac\" = ''");
        await Assert.ThrowsAsync<AuditIntegrityException>(
            () => new DatabaseInitializer(context, integrityKey).InitializeAsync());
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
