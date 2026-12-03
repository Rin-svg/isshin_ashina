namespace IsshinAsshina.Core.Abstractions;

public interface ITicketSignatureService
{
    string CreateSignature(string payload);
    bool VerifySignature(string payload, string signature);
}
