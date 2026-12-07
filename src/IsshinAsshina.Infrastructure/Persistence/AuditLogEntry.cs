using System.Security.Cryptography;
using System.Text;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class AuditLogEntry
{
    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";

    private AuditLogEntry()
    {
    }

    private AuditLogEntry(
        DateTimeOffset occurredAtUtc,
        Guid? actorUserId,
        string action,
        string entityType,
        string entityId,
        string previousHash)
    {
        OccurredAtUtc = occurredAtUtc;
        OccurredAtUtcTicks = occurredAtUtc.UtcDateTime.Ticks;
        ActorUserId = actorUserId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        PreviousHash = previousHash;
        EntryHash = CalculateHash();
    }

    public long Id { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public long? OccurredAtUtcTicks { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string PreviousHash { get; private set; } = string.Empty;
    public string EntryHash { get; private set; } = string.Empty;
    public string IntegrityMac { get; private set; } = string.Empty;

    public static AuditLogEntry Create(
        DateTimeOffset occurredAtUtc,
        Guid? actorUserId,
        string action,
        string entityType,
        string entityId,
        string previousHash)
    {
        if (occurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("La date d'audit doit être fournie en UTC.", nameof(occurredAtUtc));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        return new AuditLogEntry(occurredAtUtc, actorUserId, action, entityType, entityId, previousHash);
    }

    public bool HasValidHash()
    {
        if (OccurredAtUtcTicks is null)
        {
            return false;
        }

        var expectedHash = CalculateHash();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(EntryHash),
            Encoding.ASCII.GetBytes(expectedHash));
    }

    internal void SetIntegrityMac(string integrityMac)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(integrityMac);
        IntegrityMac = integrityMac;
    }

    private string CalculateHash()
    {
        var canonicalValue = string.Join(
            '\n',
            "v1",
            OccurredAtUtcTicks!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ActorUserId?.ToString("N") ?? string.Empty,
            Action,
            EntityType,
            EntityId,
            PreviousHash);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalValue)));
    }
}
