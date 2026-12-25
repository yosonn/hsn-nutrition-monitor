using System.Text.Json;
using HSN.Nutrition;

namespace WEB_HSN.Services.Hsn;

public static class MealNutritionDisplayPolicy
{
    public static string? EstimateScope(string? warningsJson, bool hasSodium = false)
    {
        if (string.IsNullOrWhiteSpace(warningsJson)) return null;
        try
        {
            var warnings = JsonSerializer.Deserialize<string[]>(warningsJson);
            return warnings?.FirstOrDefault(value => value == MealEstimateNotes.PancakeWithoutDrink ||
                (!hasSodium && value == MealEstimateNotes.UncertainAnchovySodium));
        }
        catch (JsonException) { return null; }
    }

    public static decimal Net(decimal? original, decimal? deducted) =>
        Math.Max(0, (original ?? 0) - (deducted ?? 0));

    public static decimal? NetNullable(decimal? original, decimal? deducted, bool hasLeftover)
    {
        if (!original.HasValue || (hasLeftover && !deducted.HasValue)) return null;
        return Math.Max(0, original.Value - (deducted ?? 0));
    }
}
