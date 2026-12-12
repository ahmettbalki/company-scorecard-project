using CompanyScorecard.Api.Access;
using CompanyScorecard.Api.Infrastructure;
using CompanyScorecard.Api.Revenue;
using CompanyScorecard.Api.Targets;

namespace CompanyScorecard.Api.Scorecard;

public sealed class ScorecardReadService(
    PostgresReadSession session, PilotOrganizationQueries organizations, TargetQueries targets,
    CollectionQueries collections, TimeProvider clock)
{
    public async Task<ScorecardSnapshot> ReadAsync(Guid organizationId, DateOnly month, CancellationToken cancellationToken) =>
        (await ReadAsync(organizationId, (DateOnly?)month, cancellationToken)).Snapshot;

    public Task<(string Organization, ScorecardSnapshot Snapshot)> ReadCurrentAsync(
        Guid organizationId, CancellationToken cancellationToken) =>
        ReadAsync(organizationId, null, cancellationToken);

    private Task<(string Organization, ScorecardSnapshot Snapshot)> ReadAsync(
        Guid organizationId, DateOnly? period, CancellationToken cancellationToken) =>
        session.ReadAsync(organizationId, async (connection, transaction) =>
        {
            var organization = await organizations.ReadAsync(
                connection, transaction, organizationId, cancellationToken);
            var month = period ?? PilotOrganizationQueries.CurrentMonth(organization.TimeZone, clock.GetUtcNow());
            var target = await targets.ReadTargetAsync(
                connection, transaction, organizationId, month, cancellationToken);
            var collected = await collections.SumPaidAsync(
                connection, transaction, organizationId, month, cancellationToken);
            return (organization.Name, ScorecardSnapshot.Create(month, organization.Currency, target, collected));
        }, cancellationToken);
}
