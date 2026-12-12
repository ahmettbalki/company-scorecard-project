using Npgsql;

namespace CompanyScorecard.Api.Access;

public sealed class PilotOrganizationQueries
{
    public static DateOnly CurrentMonth(string timeZone, DateTimeOffset now)
    {
        var localTime = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        return new DateOnly(localTime.Year, localTime.Month, 1);
    }

    public async Task<(string Name, string Currency, string TimeZone)> ReadAsync(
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
}
