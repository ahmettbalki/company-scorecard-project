using CompanyScorecard.Api.Targets;

namespace CompanyScorecard.Tests;

public sealed class TargetAmountTests
{
    [Theory]
    [InlineData("TRY", "0", "0")]
    [InlineData("TRY", "1250.50", "1250.5")]
    [InlineData("TRY", "999999999999999.99", "999999999999999.99")]
    [InlineData("TRY", "1000000000000000", null)]
    [InlineData("TRY", "1250.501", null)]
    [InlineData("TRY", "1.250,50", null)]
    [InlineData("TRY", "25\n", null)]
    [InlineData("TRY", "1e2", null)]
    [InlineData("TRY", "-1", null)]
    [InlineData("TRY", "", null)]
    [InlineData("TRY", null, null)]
    [InlineData("JPY", "100", "100")]
    [InlineData("JPY", "100.0", null)]
    [InlineData("KWD", "1250.501", "1250.501")]
    [InlineData("KWD", "1250.5012", null)]
    [InlineData("CLF", "1250.5012", "1250.5012")]
    [InlineData("CLF", "1250.50123", null)]
    public void ValidatesPrecisionAndAmountBoundaries(string currency, string? input, string? expected)
    {
        Assert.True(CurrencyMinorUnits.TryGet(currency, out var digits));
        var valid = TargetAmount.TryParse(input, digits, out var amount);

        Assert.Equal(expected is not null, valid);
        if (valid)
            Assert.Equal(expected, TargetAmount.Format(amount));
    }

    [Theory]
    [InlineData("XXX")]
    [InlineData("ZZZ")]
    public void RejectsCurrenciesWithoutNumericMinorUnits(string currency) =>
        Assert.False(CurrencyMinorUnits.TryGet(currency, out _));
}
