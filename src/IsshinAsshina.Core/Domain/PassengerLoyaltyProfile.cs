namespace IsshinAsshina.Core.Domain;

public sealed record PassengerLoyaltyProfile(
    int Points,
    string TierName,
    int NextTicketDiscountPercent,
    int EligibleTicketCount);
