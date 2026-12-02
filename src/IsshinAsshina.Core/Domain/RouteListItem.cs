namespace IsshinAsshina.Core.Domain;

public sealed record RouteListItem(
    Guid Id,
    string Origin,
    string Destination,
    int DurationMinutes)
{
    public string DisplayName => $"{Origin} → {Destination} — {DurationMinutes} min";
}
