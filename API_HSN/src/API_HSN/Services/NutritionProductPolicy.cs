using HSN.Photos;

namespace API_HSN.Services;

public static class NutritionProductPolicy
{
    public const int MaxImageBytes = MealPhotoFormat.MaxBytes;

    public static bool IsUnit(string? unitMode) => unitMode is "g" or "ml";

    public static bool IsValidBase(decimal baseQuantity) => baseQuantity > 0;

    public static bool IsNonNegative(decimal? value) => !value.HasValue || value.Value >= 0;

    public static bool CanRead(int ownerUserId, int currentUserId, bool isAdmin) =>
        ownerUserId == currentUserId || isAdmin;

    public static bool CanWrite(int ownerUserId, int currentUserId) => ownerUserId == currentUserId;

    public static decimal Factor(decimal quantity, decimal baseQuantity, string productUnit, string requestedUnit)
    {
        if (quantity <= 0 || baseQuantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (!IsUnit(productUnit) || productUnit != requestedUnit) throw new ArgumentException("unit mismatch");
        return quantity / baseQuantity;
    }

    public static decimal? Scale(decimal? perBase, decimal factor) =>
        perBase.HasValue ? decimal.Round(perBase.Value * factor, 3, MidpointRounding.AwayFromZero) : null;

    public static string? DetectImageContentType(ReadOnlySpan<byte> bytes) => MealPhotoFormat.Detect(bytes);
}
