namespace IsshinAsshina.Core.Domain;

public sealed record BusListItem(Guid Id, string Registration, int SeatCapacity, BusStatus Status)
{
    public string DisplayName => $"{Registration} — {SeatCapacity} places — {Status}";
}
