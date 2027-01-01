using System.Text.RegularExpressions;

namespace POS.Application.Services.Money;

/// <summary>
/// Normalises merchant names so repeats match: trim, case, strip trailing store numbers.
/// </summary>
public static class MerchantNormalizer
{
    private static readonly Regex TrailingStoreNumber = new(
        @"[\s#.\-]*\d+\s*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Normalize(string? merchant)
    {
        if (string.IsNullOrWhiteSpace(merchant))
        {
            return string.Empty;
        }

        var value = Regex.Replace(merchant.Trim(), @"\s+", " ");
        value = value.ToLowerInvariant();

        // Strip trailing store / location numbers, including "store 12" leftovers.
        string previous;
        do
        {
            previous = value;
            value = TrailingStoreNumber.Replace(value, string.Empty).Trim();
        } while (value != previous && value.Length > 0);

        return value;
    }

    public static bool Matches(string? merchant, string? pattern)
    {
        var normalisedMerchant = Normalize(merchant);
        var normalisedPattern = Normalize(pattern);
        return normalisedMerchant.Length > 0
            && normalisedPattern.Length > 0
            && normalisedMerchant == normalisedPattern;
    }
}
