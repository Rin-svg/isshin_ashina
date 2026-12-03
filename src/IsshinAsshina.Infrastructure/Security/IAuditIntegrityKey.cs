namespace IsshinAsshina.Infrastructure.Security;

public interface IAuditIntegrityKey : IDisposable
{
    bool IsInitialized { get; }
    string CreateMac(string entryHash);
    bool VerifyMac(string entryHash, string mac);
    void MarkInitialized();
}
