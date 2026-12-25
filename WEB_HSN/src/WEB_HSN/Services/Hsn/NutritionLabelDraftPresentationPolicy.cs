using System.Text.RegularExpressions;

namespace WEB_HSN.Services.Hsn;

public static class NutritionLabelDraftPresentationPolicy
{
    public static bool CanConfirmUnit(string? rawUnit, string selectedUnit, bool explicitlyReviewedUnknown)
    {
        if (selectedUnit is not ("g" or "ml")) return false;
        var expected = ExpectedUnitMode(rawUnit);
        return expected is null ? explicitlyReviewedUnknown : expected == selectedUnit;
    }

    public static string? ExpectedUnitMode(string? rawUnit)
    {
        if (string.IsNullOrWhiteSpace(rawUnit)) return null;
        var unit = Regex.Replace(rawUnit.Trim().ToLowerInvariant(), @"\s+", "", RegexOptions.CultureInvariant);
        var hasMass = unit.Contains("毫克", StringComparison.Ordinal) || unit.Contains("公斤", StringComparison.Ordinal) ||
            unit.Contains("公克", StringComparison.Ordinal) || unit.Contains("千克", StringComparison.Ordinal) ||
            unit.Contains("克", StringComparison.Ordinal) || Regex.IsMatch(unit,
                @"(?<![a-z])(?:mg|kg|gr|g|grams?|gram)(?![a-z])", RegexOptions.CultureInvariant);
        var hasVolume = unit.Contains("毫升", StringComparison.Ordinal) || unit.Contains("公升", StringComparison.Ordinal) ||
            unit.Contains("升", StringComparison.Ordinal) || Regex.IsMatch(unit,
                @"(?<![a-z])(?:milliliters?|ml|cc|liters?|l)(?![a-z])", RegexOptions.CultureInvariant);
        if (hasMass == hasVolume) return null;
        return hasMass ? "g" : "ml";
    }
}
