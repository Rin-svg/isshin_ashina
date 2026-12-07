using System.Net;
using IsshinAsshina.Server;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class InitialSetupAccessPolicyTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public void IsAllowed_AcceptsLoopbackAddresses(string address)
    {
        Assert.True(InitialSetupAccessPolicy.IsAllowed(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("192.168.1.10")]
    [InlineData("2001:db8::1")]
    public void IsAllowed_RejectsRemoteAddresses(string address)
    {
        Assert.False(InitialSetupAccessPolicy.IsAllowed(IPAddress.Parse(address)));
    }

    [Fact]
    public void IsAllowed_RejectsMissingAddress()
    {
        Assert.False(InitialSetupAccessPolicy.IsAllowed(null));
    }
}
