using System.Globalization;

namespace CompanyScorecard.Api.Scorecard;

public sealed record ScorecardSnapshot(
    string Period, string Currency, string? Target, string Collected, string? ProgressPercent)
{
    public static ScorecardSnapshot Create(DateOnly month, string currency, decimal? target, decimal collected)
    {
        decimal? percent = target is decimal positiveTarget && positiveTarget > 0
            ? Math.Round(collected / positiveTarget * 100m, 1, MidpointRounding.AwayFromZero)
            : null;

        return new ScorecardSnapshot(
            month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            currency,
            target?.ToString("0.####", CultureInfo.InvariantCulture),
            collected.ToString("0.####", CultureInfo.InvariantCulture),
            percent?.ToString("0.#", CultureInfo.InvariantCulture));
    }
}
