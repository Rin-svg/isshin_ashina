using System.Security.Cryptography;
using System.Text;
using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

internal sealed class TestAuditIntegrityKey : IAuditIntegrityKey
{
    private readonly byte[] _key = Enumerable.Repeat((byte)0x5A, 32).ToArray();

    public bool IsInitialized { get; private set; }

    public string CreateMac(string entryHash) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(entryHash)));

    public bool VerifyMac(string entryHash, string mac)
    {
        if (mac.Length != 64 || !mac.All(Uri.IsHexDigit))
        {
            return false;
        }

        var expected = Convert.FromHexString(CreateMac(entryHash));
        return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(mac));
    }

    public void MarkInitialized() => IsInitialized = true;

    public void Dispose() => CryptographicOperations.ZeroMemory(_key);
}
