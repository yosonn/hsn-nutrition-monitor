using System.Globalization;
using System.Text.RegularExpressions;

namespace API_HSN_DDM.Services;

public static partial class MealSaveInputPolicy
{
    public const int MaxGpuResultJsonBytes = 1024 * 1024;
    public const int MaxWarningsJsonBytes = 8 * 1024;
    public const int MaxWarnings = 20;
    public const int MaxWarningLength = 200;

    public static bool IsValidGpuResultJson(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (System.Text.Encoding.UTF8.GetByteCount(value) > MaxGpuResultJsonBytes) return false;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(value);
            return document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    public static bool TryParseNutrition(string? raw, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        var match = NutritionPattern().Match(raw);
        if (!match.Success
            || !decimal.TryParse(match.Groups["first"].Value, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var first)
            || first < 0)
            return false;
        var lastText = match.Groups["last"].Value;
        if (lastText.Length == 0)
        {
            value = first;
            return true;
        }
        if (!decimal.TryParse(lastText, NumberStyles.Number, CultureInfo.InvariantCulture, out var last)
            || last < first)
            return false;
        value = (first + last) / 2m;
        return true;
    }

    public static bool TryParseOptionalNonNegative(string? raw, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            || parsed < 0)
            return false;
        value = parsed;
        return true;
    }

    public static bool TryNormalizeReviewMetadata(
        decimal? confidence,
        IEnumerable<string>? warnings,
        out string warningsJson)
    {
        warningsJson = "[]";
        if (confidence is < 0 or > 1) return false;
        var values = (warnings ?? []).Select(value => value?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        if (values.Length > MaxWarnings || values.Any(value => value!.Length > MaxWarningLength)) return false;
        warningsJson = System.Text.Json.JsonSerializer.Serialize(values);
        return System.Text.Encoding.UTF8.GetByteCount(warningsJson) <= MaxWarningsJsonBytes;
    }

    [GeneratedRegex(@"^\s*(?<first>\d+(?:\.\d+)?)\s*(?:(?:-|~|–|至)\s*(?<last>\d+(?:\.\d+)?))?\s*[^\d\-~–至]*\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NutritionPattern();
}
