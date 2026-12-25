namespace API_HSN.Services;

public static class LeftoverIntegrityPolicy
{
    public static bool ValuesAreNonNegative(params decimal?[] values) =>
        values.All(value => !value.HasValue || value.Value >= 0);

    public static bool IsWithinOriginal(decimal? leftover, decimal? original) =>
        !leftover.HasValue || !original.HasValue || leftover.Value <= original.Value;

    public static bool HasMeaningfulInput(bool hasPhoto, params decimal?[] values) =>
        hasPhoto || values.Any(value => value.HasValue);
}
