using Npgsql;

namespace CompanyScorecard.Api.Targets;

public sealed class TargetQueries
{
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
