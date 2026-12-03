namespace IsshinAsshina.Core.Domain;

public sealed record TravelClassListItem(Guid Id, string Name, decimal BaseFare)
{
    public string DisplayName => $"{Name} — {BaseFare:N0} FCFA";
}
