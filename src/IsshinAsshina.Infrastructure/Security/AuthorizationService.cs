using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class AuthorizationService(IUserSessionService sessionService) : IAuthorizationService
{
    public bool IsInRole(params UserRole[] allowedRoles)
    {
        var role = sessionService.Current?.Role;
        return role is { } currentRole
            && allowedRoles.Length > 0
            && allowedRoles.Contains(currentRole);
    }

    public void RequireRole(params UserRole[] allowedRoles)
    {
        if (!IsInRole(allowedRoles))
        {
            throw new UnauthorizedAccessException("Cette operation n'est pas autorisee pour votre role.");
        }
    }
}
