namespace IsshinAsshina.Core.Domain;

public sealed record RouteListItem(
    Guid Id,
    string Origin,
    string Destination,
    int DurationMinutes,
    double? OriginLatitude = null,
    double? OriginLongitude = null,
    double? DestinationLatitude = null,
    double? DestinationLongitude = null)
{
    public string DisplayName => $"{Origin} → {Destination} — {DurationMinutes} min";

    public string GoogleMapsUrl
    {
        get
        {
            var origin = OriginLatitude.HasValue && OriginLongitude.HasValue
                ? $"{OriginLatitude.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)},{OriginLongitude.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}"
                : Origin;
            var destination = DestinationLatitude.HasValue && DestinationLongitude.HasValue
                ? $"{DestinationLatitude.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)},{DestinationLongitude.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}"
                : Destination;
            return "https://www.google.com/maps/dir/?api=1"
                + $"&origin={Uri.EscapeDataString(origin)}"
                + $"&destination={Uri.EscapeDataString(destination)}"
                + "&travelmode=driving";
        }
    }
}
