using System.Net;
using System.Text.Json;
using CompanyScorecard.Api.Demo;
using CompanyScorecard.Api.Scorecard;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace CompanyScorecard.Tests.Integration;

public sealed class ScorecardApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task SeededDecemberMatchesExpected()
    {
        await fixture.ResetAsync();

        Assert.Equal(new ScorecardSnapshot("2026-12", "TRY", "100000", "25000", "25"), await ReadDemoAsync());
    }

    [Fact]
    public async Task MonthUsesPaymentDate()
    {
        await fixture.ResetAsync();
        await fixture.ExecuteOwnerAsync("""
            UPDATE revenue_lines SET month = '2026-11-01';
            UPDATE collections SET paid_on = '2026-12-01';
            INSERT INTO collections (organization_id, id, revenue_line_id, paid_on, amount)
            SELECT organization_id, '00000000-0000-4000-8000-000000000022', id, '2026-11-30', 6000 FROM revenue_lines;
            INSERT INTO collections (organization_id, id, revenue_line_id, paid_on, amount)
            SELECT organization_id, '00000000-0000-4000-8000-000000000023', id, '2027-01-01', 7000 FROM revenue_lines;
            """);

        Assert.Equal("25000", (await ReadDemoAsync()).Collected);
    }

    [Fact]
    public async Task PendingPlanIsNotRevenue()
    {
        await fixture.ResetAsync();
        await fixture.ExecuteOwnerAsync("DELETE FROM collections;");

        Assert.Equal(new ScorecardSnapshot("2026-12", "TRY", "100000", "0", "0"), await ReadDemoAsync());
    }

    [Fact]
    public async Task ProductionDoesNotExposeDemo()
    {
        await using var host = CreateHost("Production");
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/api/demo/scorecard", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task LoopbackWithNonlocalHostCannotReachDemoApi()
    {
        await fixture.ResetAsync();
        await using var host = CreateHost("Testing");
        var rejected = await SendDemoRequestAsync(host, "/api/demo/scorecard", IPAddress.Loopback, "example.invalid");

        Assert.Equal(StatusCodes.Status404NotFound, rejected.Response.StatusCode);
    }

    [Fact]
    public async Task ReadRoleCannotCrossTenantBoundary()
    {
        await fixture.ResetAsync();
        await fixture.ExecuteOwnerAsync("""
            INSERT INTO organizations (id, currency_code)
            VALUES ('00000000-0000-4000-8000-000000000002', 'TRY');
            INSERT INTO monthly_targets (organization_id, month, amount)
            VALUES ('00000000-0000-4000-8000-000000000002', '2026-12-01', 777);
            """);

        var cancellationToken = TestContext.Current.CancellationToken;
        await using var reader = new NpgsqlConnection(fixture.ReaderConnectionString);
        await reader.OpenAsync(cancellationToken);
        await using var transaction = await reader.BeginTransactionAsync(cancellationToken);
        await using var count = new NpgsqlCommand("SELECT COUNT(*) FROM monthly_targets", reader, transaction);
        Assert.Equal(0L, await count.ExecuteScalarAsync(cancellationToken));

        await using var scope = new NpgsqlCommand(
            "SELECT set_config('scorecard.organization_id', @organization_id, true)", reader, transaction);
        scope.Parameters.AddWithValue("organization_id", DemoAccess.OrganizationId.ToString());
        await scope.ExecuteNonQueryAsync(cancellationToken);

        Assert.Equal(1L, await count.ExecuteScalarAsync(cancellationToken));
        await using var visible = new NpgsqlCommand("SELECT amount FROM monthly_targets", reader, transaction);
        Assert.Equal(100000m, await visible.ExecuteScalarAsync(cancellationToken));
    }

    private WebApplicationFactory<Program> CreateHost(string environment) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Demo:Enabled"] = "true",
                    ["ConnectionStrings:Scorecard"] = fixture.ReaderConnectionString,
                }));
        });

    private async Task<ScorecardSnapshot> ReadDemoAsync()
    {
        await using var host = CreateHost("Testing");
        var context = await SendDemoRequestAsync(host, "/api/demo/scorecard", IPAddress.Loopback, "127.0.0.1:8080");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        var result = await JsonSerializer.DeserializeAsync<ScorecardSnapshot>(
            context.Response.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web), TestContext.Current.CancellationToken);
        return Assert.IsType<ScorecardSnapshot>(result);
    }

    private static Task<HttpContext> SendDemoRequestAsync(
        WebApplicationFactory<Program> host, string path, IPAddress address, string hostHeader) =>
        host.Server.SendAsync(request =>
        {
            request.Connection.RemoteIpAddress = address;
            request.Request.Method = HttpMethods.Get;
            request.Request.Path = path;
            request.Request.Host = new HostString(hostHeader);
        }, TestContext.Current.CancellationToken);
}
