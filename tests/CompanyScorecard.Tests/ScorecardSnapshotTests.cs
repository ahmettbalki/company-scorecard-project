using CompanyScorecard.Api.Scorecard;

namespace CompanyScorecard.Tests;

public sealed class ScorecardSnapshotTests
{
    private static readonly DateOnly December = new(2026, 12, 1);

    [Theory]
    [InlineData(null, null)]
    [InlineData("0", "0")]
    public void MissingOrZeroTargetHasNoRatio(string? target, string? expected)
    {
        decimal? value = target is null ? null : decimal.Parse(target, System.Globalization.CultureInfo.InvariantCulture);
        var scorecard = ScorecardSnapshot.Create(December, "TRY", value, 25000m);

        Assert.Equal(expected, scorecard.Target);
        Assert.Equal("25000", scorecard.Collected);
        Assert.Null(scorecard.ProgressPercent);
    }

    [Theory]
    [InlineData(7550, "7.6")]
    [InlineData(125550, "125.6")]
    [InlineData(0, "0")]
    public void RoundsHalfUpWithoutClamping(int collected, string expected)
    {
        var scorecard = ScorecardSnapshot.Create(December, "TRY", 100000m, collected);

        Assert.Equal(expected, scorecard.ProgressPercent);
        Assert.Equal(collected.ToString(System.Globalization.CultureInfo.InvariantCulture), scorecard.Collected);
    }
}
