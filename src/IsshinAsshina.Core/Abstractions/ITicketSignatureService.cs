namespace IsshinAsshina.Core.Abstractions;

public interface ITicketSignatureService
{
    Task<string> CreateSignatureAsync(string payload, CancellationToken cancellationToken = default);
    Task<bool> VerifySignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default);
}
