using System.Security.Cryptography;
using System.Text;
using IsshinAsshina.Core.Abstractions;

namespace IsshinAsshina.Infrastructure.Tickets;

public sealed class HmacTicketSignatureService : ITicketSignatureService, IDisposable
{
    private readonly byte[] _key;

    public HmacTicketSignatureService(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length < 32)
        {
            throw new ArgumentException("La clé de signature doit contenir au moins 32 octets.", nameof(key));
        }

        _key = key.ToArray();
    }

    public string CreateSignature(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(payload)));
    }

    public Task<string> CreateSignatureAsync(
        string payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateSignature(payload));
    }

    public bool VerifySignature(string payload, string signature)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(signature);
        if (signature.Length != 64 || !signature.All(Uri.IsHexDigit))
        {
            return false;
        }

        byte[] providedSignature;
        try
        {
            providedSignature = Convert.FromHexString(signature);
        }
        catch (FormatException)
        {
            return false;
        }

        var expectedSignature = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(payload));
        return CryptographicOperations.FixedTimeEquals(expectedSignature, providedSignature);
    }

    public Task<bool> VerifySignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(VerifySignature(payload, signature));
    }

    public void Dispose() => CryptographicOperations.ZeroMemory(_key);
}
