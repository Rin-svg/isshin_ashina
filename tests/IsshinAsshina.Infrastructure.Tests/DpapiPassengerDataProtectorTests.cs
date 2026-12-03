using System.Security.Cryptography;
using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class DpapiPassengerDataProtectorTests
{
    [Fact]
    public void ProtectedKeyCanBeReopenedByTheSameWindowsUser()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var directory = Path.Combine(Path.GetTempPath(), $"IsshinAsshina-{Guid.NewGuid():N}");
        var keyPath = Path.Combine(directory, "passenger-data-key.bin");
        const string passengerName = "Voyageur confidentiel";
        string encryptedName;

        try
        {
            using (var protector = new DpapiPassengerDataProtector(keyPath))
            {
                encryptedName = protector.Protect(passengerName);
            }

            var protectedKey = File.ReadAllBytes(keyPath);
            Assert.True(protectedKey.Length > 32);
            Assert.DoesNotContain(passengerName, Convert.ToBase64String(protectedKey), StringComparison.Ordinal);

            using var restoredProtector = new DpapiPassengerDataProtector(keyPath);
            Assert.Equal(passengerName, restoredProtector.Unprotect(encryptedName));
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
