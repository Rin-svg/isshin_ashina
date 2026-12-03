using System.Security.Cryptography;
using System.Runtime.Versioning;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class DpapiPassengerDataProtector : IPassengerDataProtector, IDisposable
{
    private static readonly byte[] Entropy = "IsshinAsshina.PassengerDataKey.v1"u8.ToArray();
    private readonly AesGcmPassengerDataProtector _protector;

    public DpapiPassengerDataProtector(string protectedKeyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedKeyPath);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection des données passagers nécessite Windows DPAPI.");
        }

        var key = LoadOrCreateKey(protectedKeyPath);
        _protector = new AesGcmPassengerDataProtector(key);
        CryptographicOperations.ZeroMemory(key);
    }

    public string Protect(string value) => _protector.Protect(value);

    public string Unprotect(string value) => _protector.Unprotect(value);

    public void Dispose() => _protector.Dispose();

    [SupportedOSPlatform("windows")]
    private static byte[] LoadOrCreateKey(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)
            ?? throw new ArgumentException("Le chemin de la clé doit contenir un dossier.", nameof(path)));

        if (File.Exists(path))
        {
            return UnprotectKey(File.ReadAllBytes(path));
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
            return UnprotectKey(File.ReadAllBytes(path));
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

    [SupportedOSPlatform("windows")]
    private static byte[] UnprotectKey(byte[] protectedKey)
    {
        try
        {
            var key = ProtectedData.Unprotect(protectedKey, Entropy, DataProtectionScope.CurrentUser);
            if (key.Length != 32)
            {
                CryptographicOperations.ZeroMemory(key);
                throw new CryptographicException("La clé de chiffrement persistée est invalide.");
            }

            return key;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedKey);
        }
    }
}
