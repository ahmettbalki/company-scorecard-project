using System.Security.Cryptography;
using CompanyScorecard.Api.Access;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace CompanyScorecard.Tests.Integration;

public sealed class PilotPostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18")
        .WithDatabase("pilot")
        .WithUsername("pilot_schema_owner")
        .WithPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)))
        .Build();

    private DirectoryInfo? directory;
    public string Reader { get; private set; } = "";
    public string TargetWriter { get; private set; } = "";
    public string Identity { get; private set; } = "";
    public string Operator { get; private set; } = "";
    public string Keys => Path.Combine(directory!.FullName, "keys");
    public string WebRoot => Path.Combine(directory!.FullName, "web");
    public string AtlasId { get; private set; } = "";
    public string DenizId { get; private set; } = "";
    public const string Origin = "https://pilot.test";
    public const string InitialPassword = "First-Password-88!";
    public static readonly DateTimeOffset TestTime = new(2026, 11, 30, 22, 15, 0, TimeSpan.Zero);

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await container.StartAsync(cancellationToken);
        directory = Directory.CreateTempSubdirectory("scorecard-pilot-test-");
        Directory.CreateDirectory(Keys);
        Directory.CreateDirectory(WebRoot);
        await File.WriteAllTextAsync(Path.Combine(WebRoot, "index.html"), "<title>Pilot Karne</title>", cancellationToken);

        Reader = await CreateRoleAsync("scorecard_reader");
        TargetWriter = await CreateRoleAsync("pilot_target_writer");
        Identity = await CreateRoleAsync("pilot_identity_web");
        Operator = await CreateRoleAsync("pilot_operator");
        var schema = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Database", "001-scorecard.sql"), cancellationToken);
        await ExecuteOwnerAsync(schema);

        var contextOptions = new DbContextOptionsBuilder<PilotIdentityContext>()
            .UseNpgsql(container.GetConnectionString()).Options;
        await using (var identityContext = new PilotIdentityContext(contextOptions))
            await identityContext.Database.MigrateAsync(cancellationToken);

        AtlasId = await RunOperatorAsync("create-organization", "Atlas Atölye", "TRY", "Europe/Istanbul");
        DenizId = await RunOperatorAsync("create-organization", "Deniz Atölye", "TRY", "Etc/UTC");
        await ExecuteOwnerAsync("""
            INSERT INTO monthly_targets (organization_id, month, amount) VALUES
              (@atlas, '2026-12-01', 100000), (@atlas, '2026-11-01', 48000), (@deniz, '2026-11-01', 700), (@deniz, '2026-12-01', 800);
            INSERT INTO revenue_lines (organization_id, id, month, planned_amount) VALUES
              (@atlas, '00000000-0000-4000-8000-000000000111', '2026-11-01', 50000),
              (@deniz, '00000000-0000-4000-8000-000000000222', '2026-11-01', 800);
            INSERT INTO collections (organization_id, id, revenue_line_id, paid_on, amount) VALUES
              (@atlas, gen_random_uuid(), '00000000-0000-4000-8000-000000000111', '2026-12-01', 25000),
              (@atlas, gen_random_uuid(), '00000000-0000-4000-8000-000000000111', '2026-11-30', 200),
              (@deniz, gen_random_uuid(), '00000000-0000-4000-8000-000000000222', '2026-11-30', 555),
              (@deniz, gen_random_uuid(), '00000000-0000-4000-8000-000000000222', '2026-12-01', 600);
            """, command =>
        {
            command.Parameters.AddWithValue("atlas", Guid.Parse(AtlasId));
            command.Parameters.AddWithValue("deniz", Guid.Parse(DenizId));
        });

        var targetSchema = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Database", "002-monthly-targets.sql"), cancellationToken);
        await ExecuteOwnerAsync(targetSchema);
    }

    public Dictionary<string, string?> Config() => new()
    {
        ["Pilot:Enabled"] = "true",
        ["Pilot:PublicUrl"] = Origin,
        ["Pilot:KeyDirectory"] = Keys,
        ["Pilot:WebRoot"] = WebRoot,
        ["ConnectionStrings:Scorecard"] = Reader,
        ["ConnectionStrings:PilotTargets"] = TargetWriter,
        ["ConnectionStrings:PilotIdentity"] = Identity,
        ["ConnectionStrings:PilotOperator"] = Operator,
    };

    public async Task<string> RunOperatorAsync(params string[] args)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(Config());
        builder.AddPilotAccess(operatorMode: true);
        await using var application = builder.Build();
        await using var scope = application.Services.CreateAsyncScope();
        using var output = new StringWriter();
        Assert.Equal(0, await PilotAdmin.RunAsync(scope.ServiceProvider, args, output));
        return output.ToString().Trim();
    }

    private async Task<string> CreateRoleAsync(string role)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Username = role,
            Password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
        };
        // Role names come from the fixture constants and passwords are hex.
        await ExecuteOwnerAsync($"CREATE ROLE {role} LOGIN NOSUPERUSER NOBYPASSRLS PASSWORD '{connectionString.Password}';");
        return connectionString.ConnectionString;
    }

    internal async Task ExecuteOwnerAsync(string sql, Action<NpgsqlCommand>? configure = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var owner = new NpgsqlConnection(container.GetConnectionString());
        await owner.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, owner);
        configure?.Invoke(command);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await container.DisposeAsync();
        }
        finally
        {
            directory?.Delete(recursive: true);
        }
    }
}
