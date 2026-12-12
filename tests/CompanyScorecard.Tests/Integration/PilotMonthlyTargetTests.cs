using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CompanyScorecard.Tests.Integration;

public sealed class PilotMonthlyTargetTests(PilotPostgresFixture fixture) : IClassFixture<PilotPostgresFixture>
{
    private const string TargetPath = "/api/pilot/targets";
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReadsRequestedAndCurrentOrganizationMonth()
    {
        await using var host = CreateHost();
        using var atlas = NewClient(host);
        using var deniz = NewClient(host);
        await LoginAsync(atlas, fixture.AtlasId);
        await LoginAsync(deniz, fixture.DenizId);

        using var entry = await atlas.GetAsync("/hedefler", Cancellation);
        Assert.Contains("Pilot Karne", await entry.Content.ReadAsStringAsync(Cancellation));
        using var current = await atlas.GetAsync(TargetPath, Cancellation);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        Assert.True(current.Headers.CacheControl?.NoStore);
        Assert.Equal("2026-12", Text(await JsonAsync(current), "period"));

        Assert.Equal("2026-11", Text(await TargetAsync(deniz), "period"));
        var selected = await TargetAsync(atlas, "2033-01");
        Assert.Equal("2033-01", Text(selected, "period"));
        Assert.Null(Text(selected, "target"));
        Assert.Empty(selected.GetProperty("history").EnumerateArray());
        using var invalid = await atlas.GetAsync(TargetPath + "?period=2026-13", Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ComparesOnlyCollectionsPaidInTheSameMonthLastYear()
    {
        await fixture.ExecuteOwnerAsync("""
            INSERT INTO revenue_lines (organization_id, id, month, planned_amount)
            VALUES (@atlas, 'ecd6af0a-329d-4457-a3c8-a80a8cc09702', '2025-11-01', 120000),
                   (@atlas, gen_random_uuid(), '2025-12-01', 200000);
            INSERT INTO collections (organization_id, id, revenue_line_id, paid_on, amount)
            SELECT @atlas, gen_random_uuid(), 'ecd6af0a-329d-4457-a3c8-a80a8cc09702', paid_on, amount
            FROM (VALUES (DATE '2025-11-30', 1000), (DATE '2025-12-01', 80000),
                         (DATE '2025-12-31', 2500), (DATE '2026-01-01', 9000)) AS events(paid_on, amount);
            """, command => command.Parameters.AddWithValue("atlas", Guid.Parse(fixture.AtlasId)));

        await using var host = CreateHost();
        using var atlas = NewClient(host);
        using var deniz = NewClient(host);
        await LoginAsync(atlas, fixture.AtlasId);
        await LoginAsync(deniz, fixture.DenizId);
        Assert.Equal("82500", Text(await TargetAsync(atlas, "2026-12"), "previousYearCollected"));
        Assert.Null(Text(await TargetAsync(deniz, "2026-12"), "previousYearCollected"));
        Assert.Null(Text(await TargetAsync(atlas, "0001-01"), "previousYearCollected"));
    }

    [Fact]
    public async Task CreatesATargetWithItsFirstHistoryEntry()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var owner = await LoginAsync(client, fixture.AtlasId);

        await AssertWriteAsync(client, "2027-01", "100000", null);
        var saved = await TargetAsync(client, "2027-01");
        Assert.Equal("100000", Text(saved, "target"));
        Assert.Equal("1", Text(saved, "revision"));
        var change = Assert.Single(saved.GetProperty("history").EnumerateArray());
        Assert.Null(Text(change, "previousAmount"));
        Assert.Equal("100000", Text(change, "amount"));
        Assert.Equal(owner.Email, Text(change, "actor"));
        Assert.Equal(PilotPostgresFixture.TestTime, change.GetProperty("changedAt").GetDateTimeOffset());

        await using var source = NpgsqlDataSource.Create(fixture.TargetWriter);
        var actorId = await new PostgresReadSession(source).ReadAsync(Guid.Parse(fixture.AtlasId),
            async (connection, transaction) =>
            {
                await using var command = new NpgsqlCommand(
                    "SELECT actor_id FROM monthly_target_history WHERE month = DATE '2027-01-01'", connection, transaction);
                return await command.ExecuteScalarAsync(Cancellation);
            }, Cancellation);
        Assert.Equal(owner.Id, Assert.IsType<Guid>(actorId));
    }

    [Fact]
    public async Task RevisesOnlyTheSelectedMonthAndKeepsAppendOnlyHistory()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var owner = await LoginAsync(client, fixture.AtlasId);
        var original = await TargetAsync(client, "2026-11");
        Assert.Equal("48000", Text(original, "target"));
        Assert.Equal("1", Text(original, "revision"));
        Assert.Empty(original.GetProperty("history").EnumerateArray());

        await AssertWriteAsync(client, "2026-11", "100000", "1");
        await AssertWriteAsync(client, "2026-11", "90000", "2");
        await AssertWriteAsync(client, "2026-11", "90000", "3");
        var revised = await TargetAsync(client, "2026-11");
        Assert.Equal("90000", Text(revised, "target"));
        Assert.Equal("3", Text(revised, "revision"));
        Assert.Collection(revised.GetProperty("history").EnumerateArray(),
            change =>
            {
                Assert.Equal("100000", Text(change, "previousAmount"));
                Assert.Equal("90000", Text(change, "amount"));
                Assert.Equal(owner.Email, Text(change, "actor"));
            },
            change =>
            {
                Assert.Equal("48000", Text(change, "previousAmount"));
                Assert.Equal("100000", Text(change, "amount"));
            });
        Assert.Null(Text(await TargetAsync(client, "2027-09"), "target"));

        await AssertSqlDeniedAsync(fixture.TargetWriter, "UPDATE monthly_target_history SET amount = 1");
        await AssertSqlDeniedAsync(fixture.TargetWriter, "DELETE FROM monthly_target_history");
        await AssertSqlDeniedAsync(fixture.TargetWriter, "DELETE FROM monthly_targets");
    }

    [Fact]
    public async Task RejectsInvalidAmountsAndPeriodsAndAcceptsZero()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        await LoginAsync(client, fixture.AtlasId);

        foreach (var invalid in new string?[] { null, "", "-1", "1.250,50", "1250.501", "1000000000000000" })
            await AssertWriteAsync(client, "2030-01", invalid, null, HttpStatusCode.BadRequest);
        await AssertWriteAsync(client, "2030-13", "5", null, HttpStatusCode.BadRequest);
        await AssertWriteAsync(client, "0000-01", "5", null, HttpStatusCode.BadRequest);
        await AssertWriteAsync(client, "2030-01", "5", "0", HttpStatusCode.BadRequest);
        var empty = await TargetAsync(client, "2030-01");
        Assert.Null(Text(empty, "target"));
        Assert.Empty(empty.GetProperty("history").EnumerateArray());

        await AssertWriteAsync(client, "2030-01", "1250.50", null);
        Assert.Equal("1250.5", Text(await TargetAsync(client, "2030-01"), "target"));
        await AssertWriteAsync(client, "2030-01", "0", "1");
        Assert.Equal("0", Text(await TargetAsync(client, "2030-01"), "target"));
    }

    [Fact]
    public async Task RollsBackTheTargetWhenHistoryCannotBeSaved()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        await LoginAsync(client, fixture.AtlasId);
        await AssertWriteAsync(client, "2031-03", "80", null);

        await fixture.ExecuteOwnerAsync("""
            ALTER TABLE monthly_target_history ADD CONSTRAINT test_monthly_target_audit_failure
            CHECK (month NOT IN (DATE '2031-02-01', DATE '2031-03-01')) NOT VALID
            """);
        try
        {
            await AssertWriteAsync(client, "2031-02", "10", null, HttpStatusCode.ServiceUnavailable);
            await AssertWriteAsync(client, "2031-03", "90", "1", HttpStatusCode.ServiceUnavailable);
            var empty = await TargetAsync(client, "2031-02");
            var original = await TargetAsync(client, "2031-03");
            Assert.Null(Text(empty, "target"));
            Assert.Empty(empty.GetProperty("history").EnumerateArray());
            Assert.Equal("80", Text(original, "target"));
            Assert.Equal("1", Text(original, "revision"));
            Assert.Single(original.GetProperty("history").EnumerateArray());
        }
        finally
        {
            await fixture.ExecuteOwnerAsync("ALTER TABLE monthly_target_history DROP CONSTRAINT test_monthly_target_audit_failure");
        }

        await AssertWriteAsync(client, "2031-02", "10", null);
        await AssertWriteAsync(client, "2031-03", "90", "1");
        Assert.Single((await TargetAsync(client, "2031-02")).GetProperty("history").EnumerateArray());
        Assert.Equal(2, (await TargetAsync(client, "2031-03")).GetProperty("history").GetArrayLength());
    }

    [Fact]
    public async Task RejectsStaleCreateAndUpdateWithoutDuplicatingHistory()
    {
        await using var host = CreateHost();
        using var first = NewClient(host);
        using var second = NewClient(host);
        await LoginAsync(first, fixture.AtlasId);
        await LoginAsync(second, fixture.AtlasId);
        const string period = "2034-04";
        Assert.Null(Text(await TargetAsync(first, period), "revision"));
        Assert.Null(Text(await TargetAsync(second, period), "revision"));

        var firstResult = await RaceAsync(first, second, period, "100", "200", null);
        var original = await TargetAsync(first, period);
        Assert.Equal(firstResult, Text(original, "target"));
        Assert.Single(original.GetProperty("history").EnumerateArray());
        var revision = Text(original, "revision");
        Assert.Equal(revision, Text(await TargetAsync(second, period), "revision"));

        var secondResult = await RaceAsync(first, second, period, "300", "400", revision);
        var updated = await TargetAsync(second, period);
        Assert.Equal(secondResult, Text(updated, "target"));
        Assert.Equal("2", Text(updated, "revision"));
        Assert.Equal(2, updated.GetProperty("history").GetArrayLength());
        Assert.Equal(firstResult, Text(updated.GetProperty("history")[0], "previousAmount"));
        await AssertWriteAsync(second, period, secondResult, revision, HttpStatusCode.Conflict);
        Assert.Equal(2, (await TargetAsync(first, period)).GetProperty("history").GetArrayLength());
    }

    [Fact]
    public async Task EnforcesOwnerAccessCsrfAndCurrentMembership()
    {
        await using var host = CreateHost();
        using var anonymous = NewClient(host);
        using var anonymousView = await anonymous.GetAsync(TargetPath, Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousView.StatusCode);
        await AssertWriteAsync(anonymous, "2032-05", "10", null, HttpStatusCode.Unauthorized);
        foreach (var role in new[] { "Finance", "Sales", "Viewer" })
        {
            using var other = NewClient(host);
            await LoginAsync(other, fixture.AtlasId, role);
            using var forbidden = await other.GetAsync(TargetPath, Cancellation);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            await AssertWriteAsync(other, "2032-05", "10", null, HttpStatusCode.Forbidden);
        }

        using var client = NewClient(host);
        var owner = await LoginAsync(client, fixture.AtlasId);
        using var missingToken = await client.PutAsJsonAsync(TargetPath + "/2032-05",
            new { amount = "10", expectedRevision = (string?)null }, Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        Assert.Null(Text(await TargetAsync(client, "2032-05"), "target"));

        await fixture.RunOperatorAsync("revoke", owner.Email);
        await AssertWriteAsync(client, "2032-05", "10", null, HttpStatusCode.Unauthorized);
        using var revoked = await client.GetAsync(TargetPath, Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        using var activeOwner = NewClient(host);
        await LoginAsync(activeOwner, fixture.AtlasId);
        Assert.Null(Text(await TargetAsync(activeOwner, "2032-05"), "target"));
    }

    [Fact]
    public async Task DeniesTargetAccessAfterRoleChangeWithPreviouslyIssuedScope()
    {
        await using var host = CreateHost();
        using var browser = NewClient(host);
        var account = await LoginAsync(browser, fixture.AtlasId);
        const string period = "2032-07";
        await AssertWriteAsync(browser, period, "100", null);
        var original = await TargetAsync(browser, period);
        var scope = Assert.Single(browser.DefaultRequestHeaders.GetValues("X-Pilot-Target-Scope"));

        await fixture.ExecuteOwnerAsync("""
            UPDATE pilot_identity."AspNetUsers" SET "Role" = 'Finance' WHERE "Id" = @account
            """, command => command.Parameters.AddWithValue("account", account.Id));
        using var session = await browser.GetAsync("/api/pilot/session", Cancellation);
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        var membership = await JsonAsync(session);
        Assert.True(membership.GetProperty("canReadScorecard").GetBoolean());
        Assert.False(membership.GetProperty("canManageTargets").GetBoolean());
        Assert.Equal(scope, Assert.Single(browser.DefaultRequestHeaders.GetValues("X-Pilot-Target-Scope")));

        using var deniedRead = await browser.GetAsync(TargetPath + "?period=" + period, Cancellation);
        Assert.Equal(HttpStatusCode.Forbidden, deniedRead.StatusCode);
        using var deniedWrite = await WriteAsync(browser, period, "200", Text(original, "revision"));
        Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);

        using var activeOwner = NewClient(host);
        await LoginAsync(activeOwner, fixture.AtlasId);
        var current = await TargetAsync(activeOwner, period);
        Assert.Equal("100", Text(current, "target"));
        Assert.Equal(Text(original, "revision"), Text(current, "revision"));
        Assert.Equal(original.GetProperty("history").GetRawText(), current.GetProperty("history").GetRawText());
    }

    [Fact]
    public async Task KeepsTargetsAndHistoryInsideTheCurrentTenant()
    {
        await using var host = CreateHost();
        using var atlas = NewClient(host);
        using var deniz = NewClient(host);
        var atlasOwner = await LoginAsync(atlas, fixture.AtlasId);
        var denizOwner = await LoginAsync(deniz, fixture.DenizId);
        const string period = "2032-01";
        await AssertWriteAsync(deniz, period, "200", null);
        await AssertWriteAsync(atlas, period, "100", null, suppliedOrganization: fixture.DenizId);

        using var supplied = await atlas.GetAsync(TargetPath + "?period=" + period + "&organizationId=" + fixture.DenizId, Cancellation);
        Assert.Equal(HttpStatusCode.OK, supplied.StatusCode);
        var a = await JsonAsync(supplied);
        var d = await TargetAsync(deniz, period);
        Assert.Equal("100", Text(a, "target"));
        Assert.Equal("200", Text(d, "target"));
        Assert.Equal(atlasOwner.Email, Text(Assert.Single(a.GetProperty("history").EnumerateArray()), "actor"));
        Assert.Equal(denizOwner.Email, Text(Assert.Single(d.GetProperty("history").EnumerateArray()), "actor"));

        const string countSql = """
            SELECT (SELECT count(*) FROM monthly_targets WHERE organization_id = @organization_id),
                   (SELECT count(*) FROM monthly_target_history WHERE organization_id = @organization_id)
            """;
        await using var source = NpgsqlDataSource.Create(fixture.TargetWriter);
        await using (var unscoped = await source.OpenConnectionAsync(Cancellation))
            await AssertCountsAsync(unscoped, null, countSql, Guid.Parse(fixture.DenizId));
        var atlasId = Guid.Parse(fixture.AtlasId);
        await new PostgresReadSession(source).ReadAsync(atlasId, async (connection, transaction) =>
        {
            await AssertCountsAsync(connection, transaction, countSql, Guid.Parse(fixture.DenizId));
            return true;
        }, Cancellation);
        await AssertSqlDeniedAsync(fixture.Reader, "INSERT INTO monthly_targets (amount) VALUES (1)");
        await AssertSqlDeniedAsync(fixture.Identity, "SELECT count(*) FROM monthly_target_history");
        await AssertSqlDeniedAsync(fixture.TargetWriter, "SELECT count(*) FROM pilot_identity.\"AspNetUsers\"");
        await AssertSqlDeniedAsync(fixture.TargetWriter, "SELECT count(*) FROM collections");
    }

    [Fact]
    public async Task RejectsAnOpenFormAfterTheAuthenticatedAccountChanges()
    {
        await using var host = CreateHost();
        using var browser = NewClient(host);
        await LoginAsync(browser, fixture.AtlasId);
        var originalScope = Assert.Single(browser.DefaultRequestHeaders.GetValues("X-Pilot-Target-Scope"));
        const string period = "2032-09";
        Assert.Null(Text(await TargetAsync(browser, period), "revision"));

        await LoginAsync(browser, fixture.DenizId);
        var currentScope = Assert.Single(browser.DefaultRequestHeaders.GetValues("X-Pilot-Target-Scope"));
        Assert.NotEqual(originalScope, currentScope);
        browser.DefaultRequestHeaders.Remove("X-Pilot-Target-Scope");
        browser.DefaultRequestHeaders.Add("X-Pilot-Target-Scope", originalScope);

        using var staleRead = await browser.GetAsync(TargetPath + "?period=" + period, Cancellation);
        Assert.Equal(HttpStatusCode.Forbidden, staleRead.StatusCode);
        Assert.Equal("pilot_target_scope_changed", Text(await JsonAsync(staleRead), "code"));
        using var staleWrite = await WriteAsync(browser, period, "100", null);
        Assert.Equal(HttpStatusCode.Forbidden, staleWrite.StatusCode);
        Assert.Equal("pilot_target_scope_changed", Text(await JsonAsync(staleWrite), "code"));

        browser.DefaultRequestHeaders.Remove("X-Pilot-Target-Scope");
        browser.DefaultRequestHeaders.Add("X-Pilot-Target-Scope", currentScope);
        var current = await TargetAsync(browser, period);
        Assert.Null(Text(current, "target"));
        Assert.Empty(current.GetProperty("history").EnumerateArray());
        await AssertWriteAsync(browser, period, "200", null);
        Assert.Equal("200", Text(await TargetAsync(browser, period), "target"));
    }

    [Fact]
    public async Task UpdatesTheCurrentScorecardFromTheSavedTarget()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        await LoginAsync(client, fixture.AtlasId);
        var existing = await TargetAsync(client, "2026-12");
        await AssertWriteAsync(client, "2026-12", "100000", Text(existing, "revision"));
        await AssertCardAsync(client, "100000", "25");
        await AssertWriteAsync(client, "2026-10", "35000", null);
        await AssertCardAsync(client, "100000", "25");
        var current = await TargetAsync(client, "2026-12");
        await AssertWriteAsync(client, "2026-12", "50000", Text(current, "revision"));
        await AssertCardAsync(client, "50000", "50");
        var changed = await TargetAsync(client, "2026-12");
        await AssertWriteAsync(client, "2026-12", "0", Text(changed, "revision"));
        await AssertCardAsync(client, "0", null);
    }

    [Fact]
    public async Task PilotWithoutTargetConnectionStillReadsTheScorecard()
    {
        await using var host = CreateHost(enableTargets: false);
        using var client = NewClient(host);
        await LoginAsync(client, fixture.DenizId, enableTargets: false);
        using var card = await client.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.OK, card.StatusCode);
        using var targets = await client.GetAsync(TargetPath, Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, targets.StatusCode);
    }

    private WebApplicationFactory<Program> CreateHost(bool enableTargets = true) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            var config = fixture.Config();
            if (!enableTargets)
                config["ConnectionStrings:PilotTargets"] = null;
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(config));
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider, FrozenClock>());
        });

    private static HttpClient NewClient(WebApplicationFactory<Program> host) =>
        host.CreateClient(new() { BaseAddress = new Uri(PilotPostgresFixture.Origin), AllowAutoRedirect = false });

    private async Task<(Guid Id, string Email)> LoginAsync(
        HttpClient client, string organization, string role = "Owner", bool enableTargets = true)
    {
        var email = $"{Guid.NewGuid():N}@pilot.test";
        var link = new Uri(await fixture.RunOperatorAsync("create-account", organization, email, role));
        var parts = link.Fragment[1..].Split("&proof=", 2);
        var id = Guid.Parse(parts[0]["account=".Length..]);
        using var setup = await SendAsync(client, HttpMethod.Post, "/api/pilot/password",
            new { accountId = id, proof = Uri.UnescapeDataString(parts[1]), password = PilotPostgresFixture.InitialPassword });
        Assert.Equal(HttpStatusCode.NoContent, setup.StatusCode);
        using var login = await SendAsync(client, HttpMethod.Post, "/api/pilot/login",
            new { email, password = PilotPostgresFixture.InitialPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var expected = enableTargets && role == "Owner";
        var capabilities = await JsonAsync(login);
        Assert.Equal(expected, capabilities.GetProperty("canManageTargets").GetBoolean());
        var scope = Text(capabilities, "targetScope");
        client.DefaultRequestHeaders.Remove("X-Pilot-Target-Scope");
        if (expected)
        {
            Assert.NotNull(scope);
            client.DefaultRequestHeaders.Add("X-Pilot-Target-Scope", scope);
        }
        else
            Assert.Null(scope);
        using var session = await client.GetAsync("/api/pilot/session", Cancellation);
        var currentSession = await JsonAsync(session);
        Assert.Equal(expected, currentSession.GetProperty("canManageTargets").GetBoolean());
        Assert.Equal(scope, Text(currentSession, "targetScope"));
        return (id, email);
    }

    private static async Task AssertWriteAsync(HttpClient client, string period, string? amount, string? expectedRevision,
        HttpStatusCode status = HttpStatusCode.NoContent, string? suppliedOrganization = null)
    {
        using var response = await WriteAsync(client, period, amount, expectedRevision, suppliedOrganization);
        Assert.Equal(status, response.StatusCode);
    }

    private static Task<HttpResponseMessage> WriteAsync(HttpClient client, string period, string? amount,
        string? expectedRevision, string? suppliedOrganization = null) =>
        SendAsync(client, HttpMethod.Put, TargetPath + "/" + period, new { amount, expectedRevision, organizationId = suppliedOrganization });

    private static async Task<string> RaceAsync(HttpClient first, HttpClient second, string period,
        string firstAmount, string secondAmount, string? revision)
    {
        var responses = await Task.WhenAll(
            WriteAsync(first, period, firstAmount, revision), WriteAsync(second, period, secondAmount, revision));
        using var firstResult = responses[0];
        using var secondResult = responses[1];
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        return firstResult.StatusCode == HttpStatusCode.NoContent ? firstAmount : secondAmount;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object data)
    {
        using var seed = await client.GetAsync("/api/pilot/csrf", Cancellation);
        seed.EnsureSuccessStatusCode();
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(data) };
        request.Headers.Add("X-CSRF-TOKEN", Text(await JsonAsync(seed), "token"));
        return await client.SendAsync(request, Cancellation);
    }

    private static async Task<JsonElement> TargetAsync(HttpClient client, string? period = null)
    {
        using var response = await client.GetAsync(period is null ? TargetPath : TargetPath + "?period=" + period, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await JsonAsync(response);
    }

    private static async Task AssertCardAsync(HttpClient client, string target, string? progress)
    {
        using var response = await client.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var card = (await JsonAsync(response)).GetProperty("scorecard");
        Assert.Equal("25000", Text(card, "collected"));
        Assert.Equal(target, Text(card, "target"));
        Assert.Equal(progress, Text(card, "progressPercent"));
    }

    private static async Task AssertSqlDeniedAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(sql, connection);
        var failure = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancellation));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, failure.SqlState);
    }

    private static async Task AssertCountsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string sql, Guid organizationId)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("organization_id", organizationId);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        Assert.True(await rows.ReadAsync(Cancellation));
        Assert.Equal(0L, rows.GetInt64(0));
        Assert.Equal(0L, rows.GetInt64(1));
    }

    private static string? Text(JsonElement json, string field) => json.GetProperty(field).GetString();

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(Cancellation);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: Cancellation);
        return json.RootElement.Clone();
    }

    private sealed class FrozenClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => PilotPostgresFixture.TestTime;
    }
}
