using System.Globalization;
using System.Text.RegularExpressions;

namespace CompanyScorecard.Api.Targets;

public static partial class TargetAmount
{
    public static bool TryParse(string? text, int minorUnits, out decimal amount)
    {
        amount = 0;
        if (text is not { Length: > 0 and <= 20 } || !DecimalText().IsMatch(text))
            return false;

        var separator = text.IndexOf('.');
        if (separator >= 0 && text.Length - separator - 1 > minorUnits)
            return false;

        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
    }

    public static string Format(decimal amount) => amount.ToString("0.####", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\A[0-9]{1,15}(\.[0-9]{1,4})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex DecimalText();
}
