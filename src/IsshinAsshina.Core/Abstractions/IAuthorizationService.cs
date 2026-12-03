using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IAuthorizationService
{
    bool IsInRole(params UserRole[] allowedRoles);
    void RequireRole(params UserRole[] allowedRoles);
}
