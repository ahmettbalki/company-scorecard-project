using Npgsql;

namespace CompanyScorecard.Api.Revenue;

public sealed class CollectionQueries
{
    public async Task<decimal> SumPaidAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid organizationId,
        DateOnly month,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            SELECT COALESCE(SUM(amount), 0::numeric)
            FROM collections
            WHERE organization_id = @organization_id
              AND paid_on >= @first_day AND paid_on < @next_month
            """, connection, transaction);
        command.Parameters.AddWithValue("organization_id", organizationId);
        command.Parameters.AddWithValue("first_day", month);
        command.Parameters.AddWithValue("next_month", month.AddMonths(1));
        return (decimal)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
