namespace IsshinAsshina.Core.Domain;

public sealed class Route
{
    private Route()
    {
    }

    public Route(
        string origin,
        string destination,
        int durationMinutes,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null)
    {
        Origin = ValidateLocation(origin, nameof(origin));
        Destination = ValidateLocation(destination, nameof(destination));
        if (string.Equals(Origin, Destination, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Le départ et la destination doivent être différents.", nameof(destination));
        }

        if (durationMinutes is < 1 or > 2880)
        {
            throw new ArgumentOutOfRangeException(nameof(durationMinutes), "La durée doit être comprise entre 1 minute et 48 heures.");
        }

        ValidateCoordinates(originLatitude, originLongitude, nameof(originLatitude));
        ValidateCoordinates(destinationLatitude, destinationLongitude, nameof(destinationLatitude));
        Id = Guid.NewGuid();
        DurationMinutes = durationMinutes;
        OriginLatitude = originLatitude;
        OriginLongitude = originLongitude;
        DestinationLatitude = destinationLatitude;
        DestinationLongitude = destinationLongitude;
    }
        public void Update(
        string origin,
        string destination,
        int durationMinutes,
        double? originLatitude = null,
        double? originLongitude = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null)
    {
        // On passe par le constructeur pour appliquer exactement les mêmes validations.
        var validated = new Route(
            origin,
            destination,
            durationMinutes,
            originLatitude,
            originLongitude,
            destinationLatitude,
            destinationLongitude);
        Origin = validated.Origin;
        Destination = validated.Destination;
        DurationMinutes = validated.DurationMinutes;
        OriginLatitude = validated.OriginLatitude;
        OriginLongitude = validated.OriginLongitude;
        DestinationLatitude = validated.DestinationLatitude;
        DestinationLongitude = validated.DestinationLongitude;
    }

    public Guid Id { get; private set; }
    public string Origin { get; private set; } = string.Empty;
    public string Destination { get; private set; } = string.Empty;
    public int DurationMinutes { get; private set; }
    public double? OriginLatitude { get; private set; }
    public double? OriginLongitude { get; private set; }
    public double? DestinationLatitude { get; private set; }
    public double? DestinationLongitude { get; private set; }

    private static string ValidateLocation(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var normalizedValue = value.Trim();
        if (normalizedValue.Length > 100)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Le nom de ville ne peut dépasser 100 caractères.");
        }

        return normalizedValue;
    }

    private static void ValidateCoordinates(double? latitude, double? longitude, string parameterName)
    {
        if (latitude.HasValue != longitude.HasValue)
        {
            throw new ArgumentException("La latitude et la longitude doivent être renseignées ensemble.", parameterName);
        }

        if (latitude is { } lat && (!double.IsFinite(lat) || lat is < -90 or > 90))
        {
            throw new ArgumentOutOfRangeException(parameterName, "La latitude doit être comprise entre -90 et 90.");
        }

        if (longitude is { } lon && (!double.IsFinite(lon) || lon is < -180 or > 180))
        {
            throw new ArgumentOutOfRangeException(parameterName, "La longitude doit être comprise entre -180 et 180.");
        }
    }
}
