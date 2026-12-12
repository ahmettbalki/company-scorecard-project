using System.Globalization;
using CompanyScorecard.Api.Access;
using Npgsql;

namespace CompanyScorecard.Api.Targets;

public static class MonthlyTargetEndpoints
{
    public static void MapMonthlyTargetEndpoints(this RouteGroupBuilder pilotApi)
    {
        var targets = pilotApi.MapGroup("/targets").RequireAuthorization(policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.Resource is HttpContext http
                && http.User.Identity?.IsAuthenticated == true
                && PilotAccess.Member(http).CanManageTargets));
        targets.AddEndpointFilter((invocation, next) =>
        {
            var context = invocation.HttpContext;
            var scope = context.Request.Headers["X-Pilot-Target-Scope"];
            return scope.Count == 1 && string.Equals(scope[0], PilotAccess.Member(context).TargetScope(), StringComparison.Ordinal)
                ? next(invocation)
                : ValueTask.FromResult<object?>(Problem(403, "pilot_target_scope_changed"));
        });
        targets.MapGet("", ReadAsync);
        targets.MapPut("/{period}", SaveAsync).AddEndpointFilter(PilotEndpoints.ValidateCsrfAsync);
    }

    private static async Task<IResult> ReadAsync(string? period, HttpContext http,
        MonthlyTargetService targets, CancellationToken cancellationToken)
    {
        DateOnly? requested = null;
        if (period is not null)
        {
            if (!TryReadPeriod(period, out var parsed))
                return Problem(400, "pilot_target_period_invalid");
            requested = parsed;
        }

        try
        {
            return Results.Ok(await targets.ReadAsync(PilotAccess.Member(http).OrganizationId, requested, cancellationToken));
        }
        catch (NpgsqlException)
        {
            return Problem(503, "pilot_target_data_unavailable");
        }
    }

    private static async Task<IResult> SaveAsync(string period, TargetInput input, HttpContext http,
        MonthlyTargetService targets, CancellationToken cancellationToken)
    {
        if (!TryReadPeriod(period, out var requested))
            return Problem(400, "pilot_target_period_invalid");

        long? expectedRevision = null;
        if (input.ExpectedRevision is { } revision)
        {
            if (revision.Length > 19 || !long.TryParse(revision, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
                return Problem(400, "pilot_target_revision_invalid");
            expectedRevision = parsed;
        }

        try
        {
            var result = await targets.SaveAsync(PilotAccess.Member(http), requested, input.Amount,
                expectedRevision, cancellationToken);
            return result switch
            {
                TargetSaveOutcome.Saved => Results.NoContent(),
                TargetSaveOutcome.Conflict => Problem(409, "pilot_target_conflict"),
                TargetSaveOutcome.InvalidAmount => Problem(400, "pilot_target_amount_invalid"),
                TargetSaveOutcome.UnsupportedCurrency => Problem(409, "pilot_target_currency_unsupported"),
                _ => throw new InvalidOperationException("Unexpected target save outcome."),
            };
        }
        catch (NpgsqlException)
        {
            return Problem(503, "pilot_target_save_unavailable");
        }
    }

    private static bool TryReadPeriod(string value, out DateOnly date)
    {
        date = default;
        return value.Length == 7 && DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static IResult Problem(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    private sealed record TargetInput(string? Amount, string? ExpectedRevision);
}
