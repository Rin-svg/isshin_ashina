namespace IsshinAsshina.Core.Domain;

public sealed class TravelClass
{
    private TravelClass()
    {
    }

    public TravelClass(
        string name,
        decimal baseFare,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0)
    {
        Id = Guid.NewGuid();
        Update(name, baseFare, category, includedBaggageKg);
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal BaseFare { get; private set; }
    public TicketCategory Category { get; private set; }
    public int IncludedBaggageKg { get; private set; }

    public void Update(
        string name,
        decimal baseFare,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0)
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

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category));
        }

        if (includedBaggageKg is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(includedBaggageKg),
                "La franchise bagage doit être comprise entre 0 et 100 kg.");
        }

        Name = normalizedName;
        BaseFare = decimal.Round(baseFare, 2, MidpointRounding.AwayFromZero);
        Category = category;
        IncludedBaggageKg = includedBaggageKg;
    }
}
