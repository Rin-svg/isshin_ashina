using System.Security.Cryptography;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Infrastructure.Tickets;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class DpapiTicketSignatureService : ITicketSignatureService, IDisposable
{
    private static readonly byte[] Entropy = "IsshinAsshina.TicketSigningKey.v1"u8.ToArray();
    private readonly HmacTicketSignatureService _signer;

    public DpapiTicketSignatureService(string protectedKeyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedKeyPath);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection de la clé de billet nécessite Windows DPAPI.");
        }

        var key = LoadOrCreateKey(protectedKeyPath);
        _signer = new HmacTicketSignatureService(key);
        CryptographicOperations.ZeroMemory(key);
    }

    public string CreateSignature(string payload) => _signer.CreateSignature(payload);

    public bool VerifySignature(string payload, string signature) =>
        _signer.VerifySignature(payload, signature);

    public Task<string> CreateSignatureAsync(
        string payload,
        CancellationToken cancellationToken = default) =>
        _signer.CreateSignatureAsync(payload, cancellationToken);

    public Task<bool> VerifySignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default) =>
        _signer.VerifySignatureAsync(payload, signature, cancellationToken);

    public void Dispose() => _signer.Dispose();

    private static byte[] LoadOrCreateKey(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection de la clé de billet nécessite Windows DPAPI.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)
            ?? throw new ArgumentException("Le chemin de la clé doit contenir un dossier.", nameof(path)));

        if (File.Exists(path))
        {
            return Unprotect(File.ReadAllBytes(path));
        }

        var key = RandomNumberGenerator.GetBytes(32);
        var protectedKey = ProtectedData.Protect(key, Entropy, DataProtectionScope.CurrentUser);
        try
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(protectedKey);
            stream.Flush(true);
            return key;
        }
        catch (IOException) when (File.Exists(path))
        {
            CryptographicOperations.ZeroMemory(key);
            return Unprotect(File.ReadAllBytes(path));
        }
        catch
        {
            CryptographicOperations.ZeroMemory(key);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedKey);
        }
    }

    private static byte[] Unprotect(byte[] protectedKey)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection de la clé de billet nécessite Windows DPAPI.");
        }

        try
        {
            var key = ProtectedData.Unprotect(protectedKey, Entropy, DataProtectionScope.CurrentUser);
            if (key.Length != 32)
            {
                CryptographicOperations.ZeroMemory(key);
                throw new CryptographicException("La clé de signature persistée est invalide.");
            }

            return key;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedKey);
        }
    }
}
