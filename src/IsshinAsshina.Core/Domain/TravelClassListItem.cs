namespace IsshinAsshina.Core.Domain;

public sealed record TravelClassListItem(
    Guid Id,
    string Name,
    decimal BaseFare,
    TicketCategory Category = TicketCategory.Standard,
    int IncludedBaggageKg = 0,
    int? PromotionDiscountPercent = null,
    DateTimeOffset? PromotionStartsAtUtc = null,
    DateTimeOffset? PromotionEndsAtUtc = null)
{
    public string DisplayName =>
        $"{Name} — {GetCategoryDisplayName(Category)} — {BaseFare:N0} FCFA"
        + (PromotionDiscountPercent is { } percent
            ? $" — promo {percent}% ({PromotionStartsAtUtc?.ToLocalTime():dd/MM}–{PromotionEndsAtUtc?.ToLocalTime():dd/MM})"
            : string.Empty)
        + $" — {IncludedBaggageKg} kg bagages";

    private static string GetCategoryDisplayName(TicketCategory category) => category switch
    {
        TicketCategory.Standard => "Standard",
        TicketCategory.Vip => "VIP",
        TicketCategory.Child => "Enfant",
        _ => "Inconnue"
    };
}
