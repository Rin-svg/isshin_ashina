namespace IsshinAsshina.Core.Domain;

public sealed record BusListItem(
    Guid Id,
    string Registration,
    int SeatCapacity,
    BusStatus Status,
    DateTimeOffset? MaintenanceDueAtUtc = null)
{
    public string DisplayName => MaintenanceDueAtUtc is { } maintenanceDue
        ? $"{Registration} — {SeatCapacity} places — {Status} — maintenance {maintenanceDue.ToLocalTime():dd/MM/yyyy}"
        : $"{Registration} — {SeatCapacity} places — {Status}";
}
