namespace SadcOrderManagement.Domain.Common;

public static class SadcRegionalValidator
{
    private static readonly Dictionary<string, HashSet<string>> _allowedPairings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ZA"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ZAR" },
        ["NA"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "NAD", "ZAR" },
        ["LS"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "LSL", "ZAR" },
        ["SZ"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SZL", "ZAR" },
        ["BW"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "BWP" },
        ["ZW"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ZWL", "USD" },
        ["MZ"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MZN" },
        ["ZM"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ZMW" },
        ["TZ"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "TZS" },
        ["AO"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AOA" },
        ["MW"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MWK" },
        ["MG"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MGA" },
        ["SC"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SCR" },
        ["MU"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MUR" },
        ["CD"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CDF" },
        ["CO"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "KMF" },
    };

    public static bool IsValidCountryCode(string countryCode) =>
        _allowedPairings.ContainsKey(countryCode);

    public static bool IsValidCurrencyForCountry(string countryCode, string currencyCode) =>
        _allowedPairings.TryGetValue(countryCode, out var currencies) &&
        currencies.Contains(currencyCode);

    public static IReadOnlySet<string> GetAcceptedCurrencies(string countryCode) =>
        _allowedPairings.TryGetValue(countryCode, out var currencies)
            ? currencies
            : new HashSet<string>();

    public static IEnumerable<string> SadcCountryCodes => _allowedPairings.Keys;
}
