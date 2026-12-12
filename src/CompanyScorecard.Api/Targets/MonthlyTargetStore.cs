using CompanyScorecard.Api.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace CompanyScorecard.Api.Targets;

public sealed record MonthlyTarget(decimal Amount, long Revision);
public sealed record MonthlyTargetChange(decimal? PreviousAmount, decimal Amount, string Actor, DateTimeOffset ChangedAt);
public sealed record MonthlyTargetState(MonthlyTarget? Target, IReadOnlyList<MonthlyTargetChange> History);
public enum TargetWriteResult { Saved, Unchanged, Conflict }

public sealed class MonthlyTargetStore(NpgsqlDataSource source) : IAsyncDisposable
{
    private readonly PostgresReadSession reads = new(source);

    public Task<MonthlyTargetState> ReadAsync(Guid organizationId, DateOnly period, CancellationToken cancellationToken) =>
        reads.ReadAsync(organizationId, async (connection, transaction) =>
        {
            var target = await ReadCurrentAsync(connection, transaction, organizationId, period,
                lockRow: false, cancellationToken);
            const string sql = """
                SELECT previous_amount, amount, actor_email, changed_at
                FROM monthly_target_history
                WHERE organization_id = @organization_id AND month = @month
                ORDER BY revision DESC
                """;
            await using var command = ForPeriod(connection, transaction, sql, organizationId, period);
            await using var rows = await command.ExecuteReaderAsync(cancellationToken);
            var history = new List<MonthlyTargetChange>();
            while (await rows.ReadAsync(cancellationToken))
            {
                history.Add(new MonthlyTargetChange(
                    rows.IsDBNull(0) ? null : rows.GetDecimal(0),
                    rows.GetDecimal(1),
                    rows.GetString(2),
                    rows.GetFieldValue<DateTimeOffset>(3)));
            }

            return new MonthlyTargetState(target, history);
        }, cancellationToken);

    public async Task<TargetWriteResult> SaveAsync(
        Guid organizationId, DateOnly period, decimal amount, long? expectedRevision,
        Guid actorId, string actorEmail, DateTimeOffset changedAt, CancellationToken cancellationToken)
    {
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await PostgresReadSession.ApplyOrganizationAsync(connection, transaction, organizationId, cancellationToken);

        var previous = await ReadCurrentAsync(connection, transaction, organizationId, period,
            lockRow: true, cancellationToken);
        if (previous?.Revision != expectedRevision)
            return TargetWriteResult.Conflict;
        if (previous?.Amount == amount)
            return TargetWriteResult.Unchanged;

        var revision = (previous?.Revision ?? 0) + 1;
        var writeSql = previous is null
            ? """
              INSERT INTO monthly_targets (organization_id, month, amount)
              VALUES (@organization_id, @month, @amount)
              ON CONFLICT (organization_id, month) DO NOTHING
              """
            : """
              UPDATE monthly_targets
              SET amount = @amount, revision = @revision
              WHERE organization_id = @organization_id AND month = @month
              """;
        await using var write = ForPeriod(connection, transaction, writeSql, organizationId, period);
        write.Parameters.AddWithValue("amount", amount);
        if (previous is not null)
            write.Parameters.AddWithValue("revision", revision);
        if (await write.ExecuteNonQueryAsync(cancellationToken) != 1)
            return TargetWriteResult.Conflict;

        const string historySql = """
            INSERT INTO monthly_target_history
                (organization_id, month, revision, previous_amount, amount, actor_id, actor_email, changed_at)
            VALUES (@organization_id, @month, @revision, @previous, @amount, @actor_id, @actor_email, @changed_at)
            """;
        await using var audit = ForPeriod(connection, transaction, historySql, organizationId, period);
        audit.Parameters.AddWithValue("revision", revision);
        audit.Parameters.AddWithValue("previous", NpgsqlDbType.Numeric, (object?)previous?.Amount ?? DBNull.Value);
        audit.Parameters.AddWithValue("amount", amount);
        audit.Parameters.AddWithValue("actor_id", actorId);
        audit.Parameters.AddWithValue("actor_email", actorEmail);
        audit.Parameters.AddWithValue("changed_at", changedAt);
        await audit.ExecuteNonQueryAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return TargetWriteResult.Saved;
    }

    public ValueTask DisposeAsync() => source.DisposeAsync();

    private static async Task<MonthlyTarget?> ReadCurrentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid organizationId, DateOnly period, bool lockRow, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT amount, revision FROM monthly_targets
            WHERE organization_id = @organization_id AND month = @month
            """;
        await using var command = ForPeriod(connection, transaction, lockRow ? sql + " FOR UPDATE" : sql,
            organizationId, period);
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        return await rows.ReadAsync(cancellationToken)
            ? new MonthlyTarget(rows.GetDecimal(0), rows.GetInt64(1))
            : null;
    }

    private static NpgsqlCommand ForPeriod(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string sql, Guid organizationId, DateOnly period)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("organization_id", organizationId);
        command.Parameters.AddWithValue("month", period);
        return command;
    }
}
