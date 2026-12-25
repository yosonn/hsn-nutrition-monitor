using HSN.Photos;

namespace API_HSN_DDM.Services;

public static class ImageInputValidator
{
    public const int MaxImageBytes = MealPhotoFormat.MaxBytes;

    public static string SafeFileName(string? fileName)
    {
        var safe = Path.GetFileName(fileName ?? "");
        if (string.IsNullOrWhiteSpace(safe) || safe.Any(char.IsControl)
            || safe.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return "image.jpg";
        return safe;
    }

    public static bool IsSupportedImage(ReadOnlySpan<byte> bytes, string? contentType) =>
        MealPhotoFormat.Detect(bytes) is { } detected && string.Equals(detected, contentType, StringComparison.OrdinalIgnoreCase);

    public static bool TryDetectContentType(ReadOnlySpan<byte> bytes, out string contentType)
    {
        contentType = MealPhotoFormat.Detect(bytes) ?? "";
        return contentType.Length > 0;
    }
}
