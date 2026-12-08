namespace IsshinAsshina.Core.Domain;

public sealed record ManagedAccount(
    Guid Id,
    string Username,
    string? Email,
    UserRole Role,
    bool IsActive)
{
    public string RoleDisplayName => Role switch
    {
        UserRole.Administrator => "Administrateur",
        UserRole.Cashier => "Caissier",
        UserRole.Controller => "Contrôleur",
        _ => Role.ToString()
    };

    public string StatusDisplayName => IsActive ? "Actif" : "Désactivé";
}
