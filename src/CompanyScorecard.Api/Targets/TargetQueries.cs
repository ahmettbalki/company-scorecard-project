using Npgsql;

namespace CompanyScorecard.Api.Targets;

public sealed class TargetQueries
{
    public async Task<(string Currency, decimal? Target)> ReadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid organizationId,
        DateOnly month,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            SELECT organization.currency_code, target.amount
            FROM organizations AS organization
            LEFT JOIN monthly_targets AS target
              ON target.organization_id = organization.id AND target.month = @month
            WHERE organization.id = @organization_id
            """, connection, transaction);
        command.Parameters.AddWithValue("organization_id", organizationId);
        command.Parameters.AddWithValue("month", month);
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        if (!await rows.ReadAsync(cancellationToken))
            throw new InvalidOperationException("The scorecard organization is unavailable.");

        return (rows.GetString(0), rows.IsDBNull(1) ? null : rows.GetDecimal(1));
    }
}
