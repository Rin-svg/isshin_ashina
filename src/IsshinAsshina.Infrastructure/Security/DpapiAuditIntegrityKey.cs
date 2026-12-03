using System.Security.Cryptography;
using System.Text;

namespace IsshinAsshina.Infrastructure.Security;

public sealed class DpapiAuditIntegrityKey : IAuditIntegrityKey
{
    private static readonly byte[] Entropy = "IsshinAsshina.AuditIntegrityKey.v1"u8.ToArray();
    private readonly string _path;
    private readonly byte[] _key;
    private bool _isInitialized;
    private bool _disposed;

    public DpapiAuditIntegrityKey(string protectedKeyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedKeyPath);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection de la clé d'audit nécessite Windows DPAPI.");
        }

        _path = Path.GetFullPath(protectedKeyPath);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)
            ?? throw new ArgumentException("Le chemin de la clé doit contenir un dossier.", nameof(protectedKeyPath)));

        if (File.Exists(_path))
        {
            (_key, _isInitialized) = LoadKey();
        }
        else
        {
            _key = RandomNumberGenerator.GetBytes(32);
            try
            {
                PersistKey(createOnly: true);
            }
            catch (IOException) when (File.Exists(_path))
            {
                CryptographicOperations.ZeroMemory(_key);
                (_key, _isInitialized) = LoadKey();
            }
        }
    }

    public bool IsInitialized => _isInitialized;

    public string CreateMac(string entryHash)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryHash);
        return Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(entryHash)));
    }

    public bool VerifyMac(string entryHash, string mac)
    {
        if (_disposed || mac.Length != 64 || !mac.All(Uri.IsHexDigit))
        {
            return false;
        }

        byte[] providedMac;
        try
        {
            providedMac = Convert.FromHexString(mac);
        }
        catch (FormatException)
        {
            return false;
        }

        var expectedMac = HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(entryHash));
        return CryptographicOperations.FixedTimeEquals(expectedMac, providedMac);
    }

    public void MarkInitialized()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isInitialized)
        {
            return;
        }

        _isInitialized = true;
        try
        {
            PersistKey();
        }
        catch
        {
            _isInitialized = false;
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        CryptographicOperations.ZeroMemory(_key);
        _disposed = true;
    }

    private (byte[] Key, bool IsInitialized) LoadKey()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection de la clé d'audit nécessite Windows DPAPI.");
        }

        var protectedKey = File.ReadAllBytes(_path);
        try
        {
            var payload = ProtectedData.Unprotect(protectedKey, Entropy, DataProtectionScope.CurrentUser);
            try
            {
                if (payload.Length != 34 || payload[0] != 1 || payload[1] > 1)
                {
                    throw new CryptographicException("La clé d'intégrité persistée est invalide.");
                }

                return (payload[2..], payload[1] == 1);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(payload);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedKey);
        }
    }

    private void PersistKey(bool createOnly = false)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La protection de la clé d'audit nécessite Windows DPAPI.");
        }

        var payload = new byte[34];
        payload[0] = 1;
        payload[1] = _isInitialized ? (byte)1 : (byte)0;
        _key.CopyTo(payload, 2);
        var protectedPayload = ProtectedData.Protect(payload, Entropy, DataProtectionScope.CurrentUser);
        var temporaryPath = $"{_path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(
                       temporaryPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       4096,
                       FileOptions.WriteThrough))
            {
                stream.Write(protectedPayload);
                stream.Flush(true);
            }

            File.Move(temporaryPath, _path, !createOnly);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
            CryptographicOperations.ZeroMemory(protectedPayload);
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
