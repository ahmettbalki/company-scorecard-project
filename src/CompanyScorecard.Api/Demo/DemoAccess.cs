using System.Net;

namespace CompanyScorecard.Api.Demo;

public static class DemoAccess
{
    public static readonly Guid OrganizationId = Guid.Parse("00000000-0000-4000-8000-000000000001");
    public static readonly DateOnly Month = new(2026, 12, 1);

    public static bool IsEnabled(string environment, bool explicitlyEnabled) =>
        explicitlyEnabled && environment is "Development" or "Testing";

    public static bool AllowsAddress(IPAddress? address)
    {
        if (address?.IsIPv4MappedToIPv6 == true)
            address = address.MapToIPv4();

        return address is not null && IPAddress.IsLoopback(address);
    }

    public static bool AllowsHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || host is "127.0.0.1" or "[::1]" or "::1";
}
