using HSN.Photos;

namespace API_HSN.Services;

public static class MealSaveInputPolicy
{
    public const bool PersistedNeedsManualReview = true;
    public const int MaxImageBytes = MealPhotoFormat.MaxBytes;
    public const int MaxGpuResultJsonBytes = 1024 * 1024;
    public const int MaxWarningsJsonBytes = 8 * 1024;
    public const int MaxWarnings = 20;
    public const int MaxWarningLength = 200;

    public static bool IsSupportedImage(ReadOnlySpan<byte> bytes) => MealPhotoFormat.Detect(bytes) is not null;

    public static bool NutritionIsValid(params decimal?[] values) =>
        values.All(value => !value.HasValue || value.Value >= 0);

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

    public static bool IsValidReviewMetadata(decimal? confidence, string? warningsJson)
    {
        if (confidence is < 0 or > 1) return false;
        var value = string.IsNullOrWhiteSpace(warningsJson) ? "[]" : warningsJson;
        if (System.Text.Encoding.UTF8.GetByteCount(value) > MaxWarningsJsonBytes) return false;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array
                || document.RootElement.GetArrayLength() > MaxWarnings)
                return false;
            return document.RootElement.EnumerateArray().All(item =>
                item.ValueKind == System.Text.Json.JsonValueKind.String
                && !string.IsNullOrWhiteSpace(item.GetString())
                && item.GetString()!.Length <= MaxWarningLength);
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }
}
