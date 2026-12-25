using System.Text.Json;
using System.Text.RegularExpressions;

namespace API_HSN.Services;

public static class NutritionLabelDraftPolicy
{
    public const int ExpiryMinutes = 30;
    public const int MaxRawFieldsJsonLength = 32 * 1024;
    public const int MaxDraftListItems = 20;
    public const int MaxDraftListItemLength = 300;

    public static bool IsExpired(DateTime expiresAtUtc, DateTime nowUtc) =>
        DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc) <= DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);

    public static bool IsCurrentAttempt(int jobAttempt, int draftAttempt, int requestedAttempt) =>
        requestedAttempt > 0 && jobAttempt == requestedAttempt && draftAttempt == requestedAttempt;

    public static bool IsValidModelName(string? name) => name is null || name.Trim().Length <= 200;

    public static bool IsRawFieldsObject(JsonElement rawFields) =>
        rawFields.ValueKind == JsonValueKind.Object && rawFields.GetRawText().Length <= MaxRawFieldsJsonLength;

    public static bool IsValidLabels(IReadOnlyCollection<string>? labels) =>
        labels is not null && labels.Count <= MaxDraftListItems &&
        labels.All(value => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= MaxDraftListItemLength);

    public static string? ExpectedUnitMode(string? rawUnit)
    {
        if (string.IsNullOrWhiteSpace(rawUnit)) return null;
        var value = Regex.Replace(rawUnit.Trim().ToLowerInvariant(), @"\s+", "", RegexOptions.CultureInvariant);
        var hasMass = value.Contains("毫克", StringComparison.Ordinal) ||
            value.Contains("公斤", StringComparison.Ordinal) || value.Contains("公克", StringComparison.Ordinal) ||
            value.Contains("千克", StringComparison.Ordinal) || value.Contains("克", StringComparison.Ordinal) ||
            Regex.IsMatch(value, @"(?<![a-z])(?:mg|kg|gr|g|grams?|gram)(?![a-z])", RegexOptions.CultureInvariant);
        var hasVolume = value.Contains("毫升", StringComparison.Ordinal) || value.Contains("公升", StringComparison.Ordinal) ||
            value.Contains("升", StringComparison.Ordinal) ||
            Regex.IsMatch(value, @"(?<![a-z])(?:milliliters?|ml|cc|liters?|l)(?![a-z])", RegexOptions.CultureInvariant);
        if (hasMass == hasVolume) return null;
        return hasMass ? "g" : "ml";
    }

    public static bool HasUnitMismatch(string? rawUnit, string normalizedUnitMode) =>
        ExpectedUnitMode(rawUnit) is { } expected && expected != normalizedUnitMode;

    public static bool CanConfirmUnit(string? rawUnit, string selectedUnitMode, bool explicitlyReviewedUnknownUnit) =>
        NutritionProductPolicy.IsUnit(selectedUnitMode) &&
        (ExpectedUnitMode(rawUnit) is { } expected
            ? expected == selectedUnitMode
            : explicitlyReviewedUnknownUnit);

    public static IReadOnlyList<string> AddMissingNutrients(
        IEnumerable<string>? modelMissing,
        decimal? calories,
        decimal? protein,
        decimal? carbs,
        decimal? fat,
        decimal? sodium,
        decimal? fiber)
    {
        var missing = new HashSet<string>(modelMissing ?? [], StringComparer.OrdinalIgnoreCase);
        if (!calories.HasValue) missing.Add("calories");
        if (!protein.HasValue) missing.Add("protein");
        if (!carbs.HasValue) missing.Add("carbs");
        if (!fat.HasValue) missing.Add("fat");
        if (!sodium.HasValue) missing.Add("sodium");
        if (!fiber.HasValue) missing.Add("fiber");
        return missing.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
