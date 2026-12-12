using Npgsql;

namespace CompanyScorecard.Api.Targets;

public sealed class TargetQueries
{
    public async Task<(string Name, string Currency, string TimeZone)> ReadOrganizationAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid organizationId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            SELECT name, currency_code, time_zone
            FROM organizations
            WHERE id = @organization_id
            """, connection, transaction);
        command.Parameters.AddWithValue("organization_id", organizationId);
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        if (!await rows.ReadAsync(cancellationToken))
            throw new InvalidOperationException("The scorecard organization is unavailable.");
        return (rows.GetString(0), rows.GetString(1), rows.GetString(2));
    }

    public async Task<decimal?> ReadTargetAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid organizationId, DateOnly month, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            SELECT amount
            FROM monthly_targets
            WHERE organization_id = @organization_id AND month = @month
            """, connection, transaction);
        command.Parameters.AddWithValue("organization_id", organizationId);
        command.Parameters.AddWithValue("month", month);
        return (decimal?)await command.ExecuteScalarAsync(cancellationToken);
    }
}
