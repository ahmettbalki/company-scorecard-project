using CompanyScorecard.Api.Infrastructure;
using CompanyScorecard.Api.Revenue;
using CompanyScorecard.Api.Targets;

namespace CompanyScorecard.Api.Scorecard;

public sealed class ScorecardReadService(
    PostgresReadSession session, TargetQueries targets, CollectionQueries collections)
{
    public Task<ScorecardSnapshot> ReadAsync(Guid organizationId, DateOnly month, CancellationToken cancellationToken) =>
        session.ReadAsync(organizationId, async (connection, transaction) =>
        {
            var (currency, target) = await targets.ReadAsync(
                connection, transaction, organizationId, month, cancellationToken);
            var collected = await collections.SumPaidAsync(
                connection, transaction, organizationId, month, cancellationToken);
            return ScorecardSnapshot.Create(month, currency, target, collected);
        }, cancellationToken);
}
