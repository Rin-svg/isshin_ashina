namespace IsshinAsshina.Core.Domain;

public sealed record AuthenticationResult(
    bool IsAuthenticated,
    Guid? UserId,
    string? Username,
    UserRole? Role)
{
    public static AuthenticationResult Failed { get; } = new(false, null, null, null);

    public static AuthenticationResult Authenticated(UserAccount user) =>
        new(true, user.Id, user.Username, user.Role);
}
