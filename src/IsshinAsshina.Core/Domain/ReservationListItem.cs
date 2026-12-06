namespace IsshinAsshina.Core.Domain;

public sealed record ReservationListItem(
    Guid Id,
    Guid DepartureId,
    string SeatNumber,
    string PassengerName,
    ReservationStatus Status,
    DateTimeOffset CreatedAt,
    string TravelClassName = "Non renseignée",
    decimal FareAmount = 0,
    TicketCategory TicketCategory = TicketCategory.Standard,
    int IncludedBaggageKg = 0,
    bool CanViewFare = true,
    decimal RefundAmount = 0,
    DateTimeOffset? RefundedAtUtc = null,
    decimal AmountPaid = 0,
    PaymentMethod? LastPaymentMethod = null)
{
    public string DisplayName =>
        $"{SeatNumber} — {PassengerName} — {GetCategoryDisplayName(TicketCategory)} / {TravelClassName} "
        + $"({IncludedBaggageKg} kg){(CanViewFare ? $" — {AmountPaid:N0}/{FareAmount:N0} FCFA réglés" : string.Empty)} "
        + (CanViewFare && LastPaymentMethod is { } method ? $" — {GetPaymentMethodDisplayName(method)} " : string.Empty)
        + $"— {(RefundedAtUtc.HasValue ? "Remboursé" : GetStatusDisplayName(Status))}";

    private static string GetPaymentMethodDisplayName(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "espèces",
        PaymentMethod.MobileMoney => "mobile money",
        PaymentMethod.BankTransfer => "virement",
        PaymentMethod.Card => "carte",
        _ => "paiement"
    };

    private static string GetCategoryDisplayName(TicketCategory category) => category switch
    {
        TicketCategory.Standard => "Simple",
        TicketCategory.Vip => "VIP",
        TicketCategory.Child => "Enfant",
        _ => "Inconnue"
    };

    private static string GetStatusDisplayName(ReservationStatus status) => status switch
    {
        ReservationStatus.Reserved => "Réservé",
        ReservationStatus.Paid => "Payé",
        ReservationStatus.Boarded => "Embarqué",
        ReservationStatus.Cancelled => "Annulé",
        _ => "Inconnu"
    };
}
