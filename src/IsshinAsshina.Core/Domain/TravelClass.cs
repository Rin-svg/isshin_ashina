namespace IsshinAsshina.Core.Domain;

public sealed class TravelClass
{
    private TravelClass()
    {
    }

    public TravelClass(string name, decimal baseFare)
    {
        Id = Guid.NewGuid();
        Update(name, baseFare);
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal BaseFare { get; private set; }

    public void Update(string name, decimal baseFare)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalizedName = name.Trim();
        if (normalizedName.Length > 40)
        {
            throw new ArgumentOutOfRangeException(nameof(name), "Le nom de la classe ne peut dépasser 40 caractères.");
        }

        if (baseFare < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseFare), "Le tarif de base ne peut pas être négatif.");
        }

        Name = normalizedName;
        BaseFare = decimal.Round(baseFare, 2, MidpointRounding.AwayFromZero);
    }
}
