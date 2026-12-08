using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Abstractions;

public interface IUserSessionService
{
    UserSession? Current { get; }
    void Start(AuthenticationResult authenticationResult);
    void RecordActivity();
    void End();
    void RevokeUserSessions(Guid userId);
}
