namespace IsshinAsshina.Infrastructure.Security;

public sealed class AuditIntegrityException(string message) : Exception(message)
{
}
