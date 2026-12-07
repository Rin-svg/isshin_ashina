using IsshinAsshina.App;

namespace IsshinAsshina.App.Tests;

public sealed class ApiEndpointConfigurationTests
{
    [Fact]
    public void Resolve_UsesLocalHttpsWhenNoAddressIsConfigured()
    {
        Assert.Equal("https://localhost:5080/", ApiEndpointConfiguration.Resolve(null).AbsoluteUri);
    }

    [Theory]
    [InlineData("http://localhost:5080/", "http://localhost:5080/")]
    [InlineData("http://127.0.0.1:5080", "http://127.0.0.1:5080/")]
    [InlineData("https://api.example.test:5080", "https://api.example.test:5080/")]
    public void Resolve_AcceptsLoopbackHttpAndRemoteHttps(string input, string expected)
    {
        Assert.Equal(expected, ApiEndpointConfiguration.Resolve(input).AbsoluteUri);
    }

    [Theory]
    [InlineData("http://192.168.1.10:5080")]
    [InlineData("https://user:password@api.example.test")]
    [InlineData("https://api.example.test?redirect=http://attacker.test")]
    [InlineData("ftp://api.example.test")]
    [InlineData("not-an-url")]
    public void Resolve_RejectsUnsafeOrMalformedAddresses(string input)
    {
        Assert.Throws<InvalidOperationException>(() => ApiEndpointConfiguration.Resolve(input));
    }
}
