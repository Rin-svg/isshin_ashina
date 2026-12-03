using System.Security.Cryptography;
using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class DpapiTicketSignatureServiceTests
{
    [Fact]
    public void SignaturesRemainVerifiableAcrossInstancesWithoutPersistingPlaintextKey()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var directory = Path.Combine(Path.GetTempPath(), $"IsshinAsshina-{Guid.NewGuid():N}");
        var keyPath = Path.Combine(directory, "ticket-signing-key.bin");
        const string payload = "ISSIN|v1|reservation";
        string signature;

        try
        {
            using (var signer = new DpapiTicketSignatureService(keyPath))
            {
                signature = signer.CreateSignature(payload);
            }

            var protectedKey = File.ReadAllBytes(keyPath);
            Assert.True(protectedKey.Length > 32);

            using var restoredSigner = new DpapiTicketSignatureService(keyPath);
            Assert.True(restoredSigner.VerifySignature(payload, signature));
            Assert.False(restoredSigner.VerifySignature($"{payload}|tampered", signature));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
