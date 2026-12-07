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
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null)
    {
        Id = Guid.NewGuid();
        Update(
            name,
            baseFare,
            category,
            includedBaggageKg,
            promotionDiscountPercent,
            promotionStartsAtUtc,
            promotionEndsAtUtc);
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal BaseFare { get; private set; }
    public TicketCategory Category { get; private set; }
    public int IncludedBaggageKg { get; private set; }
    public int? PromotionDiscountPercent { get; private set; }
    public DateTimeOffset? PromotionStartsAtUtc { get; private set; }
    public DateTimeOffset? PromotionEndsAtUtc { get; private set; }

    public void Update(
        string name,
        decimal baseFare,
        TicketCategory category = TicketCategory.Standard,
        int includedBaggageKg = 0,
        int? promotionDiscountPercent = null,
        DateTimeOffset? promotionStartsAtUtc = null,
        DateTimeOffset? promotionEndsAtUtc = null)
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

        if (promotionDiscountPercent is < 1 or > 90)
        {
            if (promotionDiscountPercent is not null)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(promotionDiscountPercent),
                    "La remise promotionnelle doit être comprise entre 1 et 90 %.");
            }
        }

        if (promotionDiscountPercent is null)
        {
            if (promotionStartsAtUtc is not null || promotionEndsAtUtc is not null)
            {
                throw new ArgumentException("Une période promotionnelle exige un pourcentage de remise.");
            }
        }
        else if (!promotionStartsAtUtc.HasValue
            || !promotionEndsAtUtc.HasValue
            || promotionStartsAtUtc.Value.Offset != TimeSpan.Zero
            || promotionEndsAtUtc.Value.Offset != TimeSpan.Zero
            || promotionEndsAtUtc.Value <= promotionStartsAtUtc.Value)
        {
            throw new ArgumentException("La promotion doit avoir une période valide en UTC.");
        }

        Name = normalizedName;
        BaseFare = decimal.Round(baseFare, 2, MidpointRounding.AwayFromZero);
        Category = category;
        IncludedBaggageKg = includedBaggageKg;
        PromotionDiscountPercent = promotionDiscountPercent;
        PromotionStartsAtUtc = promotionStartsAtUtc;
        PromotionEndsAtUtc = promotionEndsAtUtc;
    }

    public decimal GetFareAt(DateTimeOffset nowUtc)
    {
        var discount = PromotionDiscountPercent is { } percent
            && PromotionStartsAtUtc <= nowUtc
            && PromotionEndsAtUtc > nowUtc
            ? percent
            : 0;
        return decimal.Round(BaseFare * (100 - discount) / 100m, 2, MidpointRounding.AwayFromZero);
    }
}
