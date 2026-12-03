using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

internal static class TestPassengerDataProtector
{
    public static IPassengerDataProtector Instance { get; } =
        new AesGcmPassengerDataProtector(Enumerable.Range(1, 32).Select(value => (byte)value).ToArray());
}
