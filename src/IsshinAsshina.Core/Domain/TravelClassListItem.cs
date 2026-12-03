namespace IsshinAsshina.Core.Domain;

public sealed record TravelClassListItem(
    Guid Id,
    string Name,
    decimal BaseFare,
    TicketCategory Category = TicketCategory.Standard,
    int IncludedBaggageKg = 0)
{
    public string DisplayName =>
        $"{Name} — {BaseFare:N0} FCFA — {IncludedBaggageKg} kg bagages — {GetCategoryDisplayName(Category)}";

    private static string GetCategoryDisplayName(TicketCategory category) => category switch
    {
        TicketCategory.Standard => "Standard",
        TicketCategory.Vip => "VIP",
        TicketCategory.Child => "Enfant",
        _ => "Inconnue"
    };
}
