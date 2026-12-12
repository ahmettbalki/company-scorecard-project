using System.Data;
using Npgsql;

namespace CompanyScorecard.Api.Infrastructure;

public sealed class PostgresReadSession(NpgsqlDataSource source)
{
    public async Task<T> ReadAsync<T>(
        Guid organizationId,
        Func<NpgsqlConnection, NpgsqlTransaction, Task<T>> read,
        CancellationToken cancellationToken)
    {
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        await ApplyOrganizationAsync(connection, transaction, organizationId, cancellationToken);

        var result = await read(connection, transaction);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal static async Task ApplyOrganizationAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid organizationId, CancellationToken cancellationToken)
    {
        await using var scope = new NpgsqlCommand(
            "SELECT set_config('scorecard.organization_id', @organization_id, true)", connection, transaction);
        scope.Parameters.AddWithValue("organization_id", organizationId.ToString());
        await scope.ExecuteNonQueryAsync(cancellationToken);
    }
}
