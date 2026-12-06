namespace IsshinAsshina.Core.Domain;

public sealed record BusListItem(
    Guid Id,
    string Registration,
    int SeatCapacity,
    BusStatus Status,
    DateTimeOffset? MaintenanceDueAtUtc = null)
{
    public string DisplayName => MaintenanceDueAtUtc is { } maintenanceDue
        ? $"{Registration} — {SeatCapacity} places — {StatusLabel} — maintenance {maintenanceDue.ToLocalTime():dd/MM/yyyy}"
        : $"{Registration} — {SeatCapacity} places — {StatusLabel}";

    private string StatusLabel => Status switch
    {
        BusStatus.Available => "Disponible",
        BusStatus.InMaintenance => "En maintenance",
        BusStatus.OutOfService => "Hors service",
        _ => Status.ToString()
    };
}
