using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Api.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CompanyScorecard.Tests.Integration;

public sealed class PilotAccessTests(PilotPostgresFixture fixture) : IClassFixture<PilotPostgresFixture>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ProvisionedAccountsAreBoundToOneOrganizationAndAnonymousRequestsAreRejected()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        using var anonymous = await client.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Contains("no-store", anonymous.Headers.CacheControl!.ToString());
        using var entry = await client.GetAsync("/karne", Cancellation);
        Assert.Contains("Pilot Karne", await entry.Content.ReadAsStringAsync(Cancellation));

        var a = await CreateAccountAsync(client, fixture.AtlasId, "Owner");
        var b = await CreateAccountAsync(client, fixture.DenizId, "Finance");
        await using var database = new NpgsqlConnection(fixture.Identity);
        await database.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand("""
            SELECT "OrganizationId", "Role" FROM pilot_identity."AspNetUsers"
            WHERE "Email" IN (@a, @b) ORDER BY "Role"
            """, database);
        command.Parameters.AddWithValue("a", a.Email);
        command.Parameters.AddWithValue("b", b.Email);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        Assert.True(await rows.ReadAsync(Cancellation));
        Assert.Equal(Guid.Parse(fixture.DenizId), rows.GetGuid(0));
        Assert.Equal("Finance", rows.GetString(1));
        Assert.True(await rows.ReadAsync(Cancellation));
        Assert.Equal(Guid.Parse(fixture.AtlasId), rows.GetGuid(0));
        Assert.Equal("Owner", rows.GetString(1));
        Assert.False(await rows.ReadAsync(Cancellation));
    }

    [Fact]
    public async Task InvalidCredentialsDoNotIdentifyAnAccountOrCreateASession()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var account = await CreateAccountAsync(client, fixture.AtlasId, "Owner");
        using var wrong = await PostAsync(client, "login", new { email = account.Email, password = "WrongPassword-123!" });
        using var unknown = await PostAsync(client, "login", new { email = NewEmail(), password = "WrongPassword-123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(wrong.StatusCode, unknown.StatusCode);
        Assert.Equal("pilot_login_invalid", (await ReadJsonAsync(wrong)).GetProperty("code").GetString());
        Assert.Equal("pilot_login_invalid", (await ReadJsonAsync(unknown)).GetProperty("code").GetString());
        using var session = await client.GetAsync("/api/pilot/session", Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
        using var withoutToken = await client.PostAsJsonAsync("/api/pilot/login",
            new { email = account.Email, password = PilotPostgresFixture.InitialPassword }, Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
    }

    [Theory]
    [InlineData("Owner", true)]
    [InlineData("Finance", true)]
    [InlineData("Viewer", true)]
    [InlineData("Sales", false)]
    public async Task ScorecardPolicyUsesTheCurrentRole(string role, bool allowed)
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var account = await CreateAccountAsync(client, fixture.AtlasId, role);
        await LoginAsync(client, account.Email, allowed);
        using var card = await client.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, card.StatusCode);
        var data = await ReadJsonAsync(card);
        if (allowed)
            Assert.Equal("Atlas Atölye", data.GetProperty("organization").GetString());
        else
            Assert.False(data.TryGetProperty("scorecard", out _));

        using var write = await PostAsync(client, "scorecard", new { target = "90000" });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, write.StatusCode);
    }

    [Fact]
    public async Task TenantScopeDoesNotLeakAcrossRequestsOrWithoutDatabaseContext()
    {
        await using var host = CreateHost(new PilotClock { UtcNow = PilotPostgresFixture.TestTime.AddHours(4) });
        using var atlas = NewClient(host);
        using var deniz = NewClient(host);
        await LoginAsync(atlas, (await CreateAccountAsync(atlas, fixture.AtlasId, "Owner")).Email);
        await LoginAsync(deniz, (await CreateAccountAsync(deniz, fixture.DenizId, "Finance")).Email);
        using var supplied = await atlas.GetAsync("/api/pilot/scorecard?organizationId=" + fixture.DenizId, Cancellation);
        using var second = await deniz.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.OK, supplied.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var atlasCard = await ReadJsonAsync(supplied);
        var denizCard = await ReadJsonAsync(second);
        Assert.Equal("Atlas Atölye", atlasCard.GetProperty("organization").GetString());
        Assert.Equal("Deniz Atölye", denizCard.GetProperty("organization").GetString());
        AssertFinancialRecord(atlasCard.GetProperty("scorecard"), "100000", "25000");
        AssertFinancialRecord(denizCard.GetProperty("scorecard"), "800", "600");

        await using var reader = new NpgsqlConnection(fixture.Reader);
        await reader.OpenAsync(Cancellation);
        await using var count = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM public.organizations),
                   (SELECT count(*) FROM public.monthly_targets),
                   (SELECT count(*) FROM public.collections)
            """, reader);
        await using (var rows = await count.ExecuteReaderAsync(Cancellation))
        {
            Assert.True(await rows.ReadAsync(Cancellation));
            Assert.Equal(0L, rows.GetInt64(0));
            Assert.Equal(0L, rows.GetInt64(1));
            Assert.Equal(0L, rows.GetInt64(2));
        }
        await using var identity = new NpgsqlConnection(fixture.Identity);
        await identity.OpenAsync(Cancellation);
        await using var financialQuery = new NpgsqlCommand("SELECT COUNT(*) FROM public.monthly_targets", identity);
        var denied = await Assert.ThrowsAsync<PostgresException>(() => financialQuery.ExecuteScalarAsync(Cancellation));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    [Fact]
    public async Task SignOutExpiryAndRevocationRemoveAccess()
    {
        var clock = new PilotClock();
        await using var host = CreateHost(clock);
        using var client = NewClient(host);
        var account = await CreateAccountAsync(client, fixture.AtlasId, "Owner");
        await LoginAsync(client, account.Email);
        using var logout = await PostAsync(client, "logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        await AssertUnauthorizedAsync(client);

        await LoginAsync(client, account.Email);
        clock.UtcNow = clock.UtcNow.AddHours(9);
        await AssertUnauthorizedAsync(client);

        await LoginAsync(client, account.Email);
        await fixture.RunOperatorAsync("revoke", account.Email);
        await AssertUnauthorizedAsync(client);
        using var response = await PostAsync(client, "login",
            new { email = account.Email, password = PilotPostgresFixture.InitialPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ScorecardUsesTheOrganizationMonthAndKeepsEmptySourceValues()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        await LoginAsync(client, (await CreateAccountAsync(client, fixture.AtlasId, "Owner")).Email);
        var december = await CardAsync(client);
        Assert.Equal("2026-12", december.GetProperty("period").GetString());
        Assert.Equal("25000", december.GetProperty("collected").GetString());

        using var empty = NewClient(host);
        var organization = await fixture.RunOperatorAsync("create-organization", "Yeni Kurum", "TRY", "Etc/UTC");
        await LoginAsync(empty, (await CreateAccountAsync(empty, organization, "Viewer")).Email);
        var november = await CardAsync(empty);
        Assert.Equal("2026-11", november.GetProperty("period").GetString());
        Assert.Equal(JsonValueKind.Null, november.GetProperty("target").ValueKind);
        Assert.Equal("0", november.GetProperty("collected").GetString());
        Assert.Equal(JsonValueKind.Null, november.GetProperty("progressPercent").ValueKind);
    }

    [Fact]
    public async Task PilotModeDoesNotExposeDemoRoutesOrDemoValues()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var organization = await fixture.RunOperatorAsync("create-organization", "Kayıtsız Kurum", "TRY", "Etc/UTC");
        await LoginAsync(client, (await CreateAccountAsync(client, organization, "Owner")).Email);
        using var demo = await client.GetAsync("/api/demo/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, demo.StatusCode);
        var card = await CardAsync(client);
        Assert.Equal(JsonValueKind.Null, card.GetProperty("target").ValueKind);
        Assert.Equal("0", card.GetProperty("collected").GetString());
    }

    [Fact]
    public async Task SetupAndResetRequireAValidOneTimeProofAndReplaceThePassword()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var account = await CreateAccountAsync(client, fixture.AtlasId, "Owner");
        await LoginAsync(client, account.Email);
        const string replacement = "New-Password-96!";
        using var usedLink = await PostAsync(client, "password", new
        {
            accountId = account.AccountId,
            proof = account.Proof,
            password = replacement,
        });
        Assert.Equal(HttpStatusCode.BadRequest, usedLink.StatusCode);

        var newLink = PasswordLink(await fixture.RunOperatorAsync("reset-password", account.Email));
        using var applied = await PostAsync(client, "password", new
        {
            accountId = newLink.AccountId,
            proof = newLink.Proof,
            password = replacement,
        });
        Assert.Equal(HttpStatusCode.NoContent, applied.StatusCode);
        using var replay = await PostAsync(client, "password", new
        {
            accountId = newLink.AccountId,
            proof = newLink.Proof,
            password = PilotPostgresFixture.InitialPassword,
        });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        using var oldPassword = await PostAsync(client, "login",
            new { email = account.Email, password = PilotPostgresFixture.InitialPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        await LoginAsync(client, account.Email, password: replacement);
    }

    [Fact]
    public async Task WebIdentityCanWriteCredentialsAndCannotWriteMembership()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        var account = await CreateAccountAsync(client, fixture.AtlasId, "Owner");
        await LoginAsync(client, account.Email);

        await using var database = new NpgsqlConnection(fixture.Identity);
        await database.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand("""
            SELECT column_name, has_column_privilege(current_user, 'pilot_identity."AspNetUsers"', column_name, 'UPDATE')
            FROM unnest(ARRAY['OrganizationId', 'Role', 'MembershipActive', 'PasswordHash', 'AccessFailedCount']) AS checked_columns(column_name)
            """, database);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        var permissions = new Dictionary<string, bool>();
        while (await rows.ReadAsync(Cancellation))
            permissions.Add(rows.GetString(0), rows.GetBoolean(1));
        Assert.False(permissions["OrganizationId"]);
        Assert.False(permissions["Role"]);
        Assert.False(permissions["MembershipActive"]);
        Assert.True(permissions["PasswordHash"]);
        Assert.True(permissions["AccessFailedCount"]);
    }

    [Fact]
    public async Task UnusedPasswordProofExpiresWithoutChangingPassword()
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        Assert.Equal(TimeSpan.FromMinutes(30),
            host.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan);
        var account = await CreateAccountAsync(client, fixture.AtlasId, "Owner");
        var unused = PasswordLink(await fixture.RunOperatorAsync("reset-password", account.Email));
        var input = new { accountId = unused.AccountId, proof = unused.Proof, password = "Replacement-123!" };

        await using var expiredHost = CreateHost(passwordProofLifetime: TimeSpan.Zero);
        using var expired = NewClient(expiredHost);
        using var rejected = await PostAsync(expired, "password", input);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("pilot_password_link_invalid", (await ReadJsonAsync(rejected)).GetProperty("code").GetString());
        await LoginAsync(client, account.Email);

        using var accepted = await PostAsync(client, "password", input);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        await LoginAsync(client, account.Email, password: input.password);
    }

    [Theory]
    [InlineData("/karne/")]
    [InlineData("/Karne")]
    [InlineData("/Parola-Belirle/")]
    public async Task PilotServerServesItsShellForAcceptedPathVariants(string path)
    {
        await using var host = CreateHost();
        using var client = NewClient(host);
        using var response = await client.GetAsync(path, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Pilot Karne", await response.Content.ReadAsStringAsync(Cancellation));
    }

    private static void AssertFinancialRecord(JsonElement record, string target, string collected)
    {
        Assert.Equal("2026-12", record.GetProperty("period").GetString());
        Assert.Equal(target, record.GetProperty("target").GetString());
        Assert.Equal(collected, record.GetProperty("collected").GetString());
    }

    private WebApplicationFactory<Program> CreateHost(PilotClock? clock = null, TimeSpan? passwordProofLifetime = null)
    {
        clock ??= new PilotClock();
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(fixture.Config()));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.ConfigureApplicationCookie(options => options.TimeProvider = clock);
                if (passwordProofLifetime is { } lifetime)
                    services.PostConfigure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = lifetime);
            });
        });
    }

    private static HttpClient NewClient(WebApplicationFactory<Program> host) => host.CreateClient(new()
    {
        BaseAddress = new Uri(PilotPostgresFixture.Origin),
        AllowAutoRedirect = false,
    });

    private static async Task AssertUnauthorizedAsync(HttpClient client)
    {
        using var card = await client.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, card.StatusCode);
    }

    private static async Task<JsonElement> CardAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/pilot/scorecard", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("scorecard");
    }

    private async Task<(string Email, Guid AccountId, string Proof)> CreateAccountAsync(
        HttpClient client, string organization, string role)
    {
        var email = NewEmail();
        var (accountId, proof) = PasswordLink(await fixture.RunOperatorAsync("create-account", organization, email, role));
        using var setup = await PostAsync(client, "password", new
        {
            accountId, proof, password = PilotPostgresFixture.InitialPassword,
        });
        Assert.Equal(HttpStatusCode.NoContent, setup.StatusCode);
        return (email, accountId, proof);
    }

    private static (Guid AccountId, string Proof) PasswordLink(string link)
    {
        var fragment = new Uri(link).Fragment[1..].Split("&proof=", 2);
        return (Guid.Parse(fragment[0]["account=".Length..]), Uri.UnescapeDataString(fragment[1]));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@pilot.test";

    private static async Task LoginAsync(HttpClient client, string email, bool allowed = true,
        string password = PilotPostgresFixture.InitialPassword)
    {
        using var login = await PostAsync(client, "login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("__Host-scorecard-pilot=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(allowed, (await ReadJsonAsync(login)).GetProperty("canReadScorecard").GetBoolean());
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string action, object input)
    {
        using var seed = await client.GetAsync("/api/pilot/csrf", Cancellation);
        seed.EnsureSuccessStatusCode();
        var token = (await ReadJsonAsync(seed)).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/pilot/" + action)
        {
            Content = JsonContent.Create(input),
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request, Cancellation);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var stream = await response.Content.ReadAsStreamAsync(Cancellation);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: Cancellation);
        return document.RootElement.Clone();
    }

    private sealed class PilotClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = PilotPostgresFixture.TestTime;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
