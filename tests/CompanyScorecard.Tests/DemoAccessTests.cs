using System.Net;
using CompanyScorecard.Api.Demo;

namespace CompanyScorecard.Tests;

public sealed class DemoAccessTests
{
    [Theory]
    [InlineData("Development", true, "127.0.0.1", true)]
    [InlineData("Testing", true, "::1", true)]
    [InlineData("Development", true, "::ffff:127.0.0.1", true)]
    [InlineData("Production", true, "127.0.0.1", false)]
    [InlineData("Staging", true, "127.0.0.1", false)]
    [InlineData("Development", false, "127.0.0.1", false)]
    [InlineData("Development", true, "192.0.2.1", false)]
    [InlineData("Development", true, null, false)]
    public void RequiresExplicitLocalDemo(string environment, bool enabled, string? ip, bool expected)
    {
        var address = ip is null ? null : IPAddress.Parse(ip);
        Assert.Equal(expected, DemoAccess.IsEnabled(environment, enabled) && DemoAccess.AllowsAddress(address));
    }

    [Theory]
    [InlineData("localhost", true)]
    [InlineData("LOCALHOST", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("[::1]", true)]
    [InlineData("::1", true)]
    [InlineData("example.invalid", false)]
    [InlineData("localhost.example.invalid", false)]
    [InlineData("", false)]
    public void AllowsOnlyLocalHostNames(string host, bool expected)
    {
        Assert.Equal(expected, DemoAccess.AllowsHost(host));
    }
}
