using System.Globalization;
using CompanyScorecard.Api.Access;
using CompanyScorecard.Api.Infrastructure;
using CompanyScorecard.Api.Revenue;

namespace CompanyScorecard.Api.Targets;

public sealed record MonthlyTargetPeriod(string Organization, string Period, string Currency, string TimeZone,
    int? MinorUnits, string? Target, string? Revision, string? PreviousYearCollected, IReadOnlyList<TargetHistoryEntry> History);

public sealed record TargetHistoryEntry(string? PreviousAmount, string Amount, string Actor, DateTimeOffset ChangedAt);

public enum TargetSaveOutcome { Saved, Conflict, InvalidAmount, UnsupportedCurrency }

public sealed class MonthlyTargetService(PostgresReadSession reads, PilotOrganizationQueries organizations,
    CollectionQueries collections, MonthlyTargetStore store, TimeProvider clock)
{
    public async Task<MonthlyTargetPeriod> ReadAsync(Guid organizationId, DateOnly? selected,
        CancellationToken cancellationToken)
    {
        var context = await reads.ReadAsync(organizationId, async (connection, transaction) =>
        {
            var organization = await organizations.ReadAsync(connection, transaction, organizationId, cancellationToken);
            var period = selected ?? PilotOrganizationQueries.CurrentMonth(organization.TimeZone, clock.GetUtcNow());
            var previousYear = period.Year > 1
                ? await collections.SumPaidAsync(connection, transaction, organizationId, period.AddYears(-1), cancellationToken)
                : 0m;
            return (Organization: organization, Period: period, PreviousYear: previousYear);
        }, cancellationToken);

        var (name, currency, timeZone) = context.Organization;
        var state = await store.ReadAsync(organizationId, context.Period, cancellationToken);
        return new MonthlyTargetPeriod(
            name, context.Period.ToString("yyyy-MM", CultureInfo.InvariantCulture), currency, timeZone,
            CurrencyMinorUnits.TryGet(currency, out var digits) ? digits : null,
            state.Target is { } target ? TargetAmount.Format(target.Amount) : null,
            state.Target?.Revision.ToString(CultureInfo.InvariantCulture),
            context.PreviousYear > 0 ? TargetAmount.Format(context.PreviousYear) : null,
            state.History.Select(change => new TargetHistoryEntry(
                change.PreviousAmount is { } previousAmount ? TargetAmount.Format(previousAmount) : null,
                TargetAmount.Format(change.Amount), change.Actor, change.ChangedAt)).ToArray());
    }

    public async Task<TargetSaveOutcome> SaveAsync(PilotUser member, DateOnly period, string? input, long? expectedRevision,
        CancellationToken cancellationToken)
    {
        var organization = await reads.ReadAsync(member.OrganizationId, (connection, transaction) =>
            organizations.ReadAsync(connection, transaction, member.OrganizationId, cancellationToken), cancellationToken);
        if (!CurrencyMinorUnits.TryGet(organization.Currency, out var digits))
            return TargetSaveOutcome.UnsupportedCurrency;
        if (!TargetAmount.TryParse(input, digits, out var amount))
            return TargetSaveOutcome.InvalidAmount;

        var result = await store.SaveAsync(member.OrganizationId, period, amount, expectedRevision,
            member.Id, member.Email ?? member.Id.ToString(), clock.GetUtcNow(), cancellationToken);
        return result == TargetWriteResult.Conflict ? TargetSaveOutcome.Conflict : TargetSaveOutcome.Saved;
    }
}
