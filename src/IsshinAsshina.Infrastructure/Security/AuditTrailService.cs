using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class AuditTrailService(
    IsshinDbContext context,
    IUserSessionService sessionService,
    TimeProvider timeProvider,
    IAuditIntegrityKey integrityKey) : IAuditTrail
{
    public async Task AppendAsync(
        string action,
        string entityType,
        string entityId,
        Guid? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        if (action.Length > 80 || entityType.Length > 80 || entityId.Length > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(action), "Les champs d'audit dépassent leur taille maximale.");
        }

        var previousHash = await context.AuditLogEntries
            .OrderByDescending(entry => entry.Id)
            .Select(entry => entry.EntryHash)
            .FirstOrDefaultAsync(cancellationToken) ?? AuditLogEntry.GenesisHash;
        var entry = AuditLogEntry.Create(
            timeProvider.GetUtcNow(),
            actorUserId ?? sessionService.Current?.UserId,
            action,
            entityType,
            entityId,
            previousHash);
        entry.SetIntegrityMac(integrityKey.CreateMac(entry.EntryHash));
        context.AuditLogEntries.Add(entry);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> VerifyIntegrityAsync(CancellationToken cancellationToken = default)
    {
        var entries = await context.AuditLogEntries
            .AsNoTracking()
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken);
        var expectedPreviousHash = AuditLogEntry.GenesisHash;

        foreach (var entry in entries)
        {
            if (!string.Equals(entry.PreviousHash, expectedPreviousHash, StringComparison.Ordinal)
                || !entry.HasValidHash()
                || !integrityKey.VerifyMac(entry.EntryHash, entry.IntegrityMac))
            {
                return false;
            }

            expectedPreviousHash = entry.EntryHash;
        }

        return true;
    }
}
