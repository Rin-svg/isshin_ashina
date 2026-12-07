using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class AuditTrailService(
    IsshinDbContext context,
    IUserSessionService sessionService,
    TimeProvider timeProvider,
    IAuditIntegrityKey integrityKey) : IAuditTrail, IAuditHistoryService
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

    public async Task<IReadOnlyList<AuditHistoryItem>> GetRecentEntriesAsync(
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (sessionService.Current?.Role != UserRole.Administrator)
        {
            throw new UnauthorizedAccessException("La consultation du journal exige un rôle administrateur.");
        }
        if (limit is < 1 or > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "La limite doit être comprise entre 1 et 200.");
        }

        var entries = await (
            from entry in context.AuditLogEntries.AsNoTracking()
            join user in context.Users.AsNoTracking()
                on entry.ActorUserId equals (Guid?)user.Id into users
            from user in users.DefaultIfEmpty()
            orderby entry.Id descending
            select new AuditHistoryItem(
                entry.Id,
                entry.OccurredAtUtc,
                user == null ? null : user.Username,
                entry.Action,
                entry.EntityType,
                entry.EntityId))
            .Take(limit)
            .ToListAsync(cancellationToken);
        return entries;
    }
}
