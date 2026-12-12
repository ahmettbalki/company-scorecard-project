using System.Security.Cryptography;
using Npgsql;
using Testcontainers.PostgreSql;

namespace CompanyScorecard.Tests.Integration;

public sealed class PostgresFixture : IAsyncLifetime
{
    public const string WebPageTitle = "Scorecard demo fixture";

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18")
        .WithDatabase("scorecard")
        .WithUsername("scorecard_owner")
        .WithPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)))
        .Build();

    public string ReaderConnectionString { get; private set; } = "";
    private DirectoryInfo? webRoot;
    public string WebRoot => webRoot?.FullName ?? throw new InvalidOperationException("The test web root is not initialized.");

    public async ValueTask InitializeAsync()
    {
        await container.StartAsync();
        var readerPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var reader = new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Username = "scorecard_reader",
            Password = readerPassword,
        };
        ReaderConnectionString = reader.ConnectionString;

        await using var owner = new NpgsqlConnection(container.GetConnectionString());
        await owner.OpenAsync();
        await using var password = new NpgsqlCommand(
            "SELECT set_config('scorecard.reader_password', @password, false)", owner);
        password.Parameters.AddWithValue("password", readerPassword);
        await password.ExecuteNonQueryAsync();
        await using var schema = new NpgsqlCommand(await SqlAsync("001-schema.sql") + await SqlAsync("001-scorecard.sql"), owner);
        await schema.ExecuteNonQueryAsync();

        webRoot = Directory.CreateTempSubdirectory("scorecard-test-web-");
        await File.WriteAllTextAsync(Path.Combine(webRoot.FullName, "index.html"),
            $"<!doctype html><title>{WebPageTitle}</title>");
    }

    public async Task ResetAsync()
    {
        await ExecuteOwnerAsync("TRUNCATE collections, monthly_targets, revenue_lines, organizations;");
        await ExecuteOwnerAsync(await SqlAsync("002-seed.sql"));
    }

    public async Task ExecuteOwnerAsync(string sql)
    {
        await using var owner = new NpgsqlConnection(container.GetConnectionString());
        await owner.OpenAsync();
        await using var command = new NpgsqlCommand(sql, owner);
        await command.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await container.DisposeAsync();
        }
        finally
        {
            webRoot?.Delete(recursive: true);
        }
    }

    private static Task<string> SqlAsync(string file) =>
        File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", file));
}
