namespace IsshinAsshina.Core.Domain;

public sealed class Route
{
    private Route()
    {
    }

    public Route(string origin, string destination, int durationMinutes)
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

        Id = Guid.NewGuid();
        DurationMinutes = durationMinutes;
    }

    public Guid Id { get; private set; }
    public string Origin { get; private set; } = string.Empty;
    public string Destination { get; private set; } = string.Empty;
    public int DurationMinutes { get; private set; }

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
}
