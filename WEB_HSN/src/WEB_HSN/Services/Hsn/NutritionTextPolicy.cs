using System.Globalization;
using System.Text.RegularExpressions;

namespace WEB_HSN.Services.Hsn;

public static partial class NutritionTextPolicy
{
    public static string CaloriesDisplay(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "--";
        var match = NutritionValuePattern().Match(raw);
        if (!match.Success
            || !decimal.TryParse(match.Groups["first"].Value, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var first)
            || first < 0)
            return "--";

        var lastText = match.Groups["last"].Value;
        if (string.IsNullOrEmpty(lastText)) return first.ToString("0.##", CultureInfo.InvariantCulture);
        if (!decimal.TryParse(lastText, NumberStyles.Number, CultureInfo.InvariantCulture, out var last)
            || last < 0 || last < first)
            return "--";
        return ((first + last) / 2m).ToString("0.##", CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"^\s*(?<first>\d+(?:\.\d+)?)\s*(?:(?:-|~|–|至)\s*(?<last>\d+(?:\.\d+)?))?\s*[^\d\-~–至]*\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NutritionValuePattern();
}
