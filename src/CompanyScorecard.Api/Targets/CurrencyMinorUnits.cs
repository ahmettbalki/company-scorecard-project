using System.Collections.Frozen;

namespace CompanyScorecard.Api.Targets;

public static class CurrencyMinorUnits
{
    // SIX, ISO 4217 List One, published 2026-09-17. Retain the entries with numeric minor units.
    // https://www.six-group.com/dam/download/financial-information/data-center/iso-currrency/lists/list-one.xml
    private static readonly string[] CodesByMinorUnits =
    [
        "CLP DJF GNF JPY KMF KRW PYG RWF UGX VND VUV XAF XOF XPF",
        "",
        "AED AFN ALL AMD AOA ARS AUD AWG AZN BAM BBD BDT BMD BND BOB BOV BRL BSD BTN BWP BYN BZD "
        + "CAD CDF CHE CHF CHW CNY COP COU CRC CUP CVE CZK DKK DOP DZD EGP ERN ETB EUR FJD FKP GBP GEL "
        + "GHS GMD GTQ GYD HKD HNL HTG HUF JMD KES KGS KHR KPW KYD KZT LAK LBP LKR LRD LSL MAD MDL MGA "
        + "MKD MMK MNT MOP MRU MUR MVR MWK MXN MXV MYR MZN NAD NGN NOK NPR NZD PAB PEN PGK PHP PKR PLN "
        + "QAR RON RSD RUB SAR SBD SCR SDG SEK SGD SHP SLE SOS SRD SSP STN SVC SYP SZL THB TJS TMT TOP "
        + "TRY TTD TWD TZS UAH USD USN UYU UZS VED VES WST XAD XCD XCG YER ZAR ZMW ZWG",
        "BHD JOD KWD LYD OMR TND",
        "CLF UYW",
    ];

    private static readonly FrozenDictionary<string, int> MinorUnits = CodesByMinorUnits
        .SelectMany((codes, digits) => codes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(code => KeyValuePair.Create(code, digits)))
        .ToFrozenDictionary(StringComparer.Ordinal);

    public static bool TryGet(string code, out int digits) => MinorUnits.TryGetValue(code, out digits);
}
