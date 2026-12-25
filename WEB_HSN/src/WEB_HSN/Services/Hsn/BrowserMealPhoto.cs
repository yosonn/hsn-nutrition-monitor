using HSN.Photos;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace WEB_HSN.Services.Hsn;

internal sealed record BrowserMealPhoto(byte[] Bytes, string ContentType, byte[]? Original)
{
    internal static async Task<BrowserMealPhoto> ReadAsync(IBrowserFile file, bool preserveOriginal = false,
        CancellationToken cancellationToken = default)
    {
        const int originalLimit = 4 * 1024 * 1024;
        byte[]? original = null;
        if (preserveOriginal && file.Size <= originalLimit &&
            file.ContentType.ToLowerInvariant() is "image/jpeg" or "image/png" or "image/webp")
        {
            original = await ReadBytesAsync(file, originalLimit, cancellationToken);
            if (MealPhotoFormat.Detect(original) is null) throw new IOException("The original photo is incomplete or unsupported.");
        }

        var resized = file;
        try
        {
            // A browser may never finish decoding an incomplete image.
            resized = await file.RequestImageFileAsync("image/jpeg", 800, 800).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(8), cancellationToken);
        }
        catch (JSException) { }
        catch (TimeoutException) { }

        var bytes = ReferenceEquals(file, resized) && original is not null
            ? original : await ReadBytesAsync(resized, MealPhotoFormat.MaxBytes, cancellationToken);
        var format = MealPhotoFormat.Detect(bytes);
        if (format is null) throw new IOException("The prepared photo is incomplete or unsupported.");
        return new(bytes, format, ReferenceEquals(bytes, original) ? null : original);
    }

    private static async Task<byte[]> ReadBytesAsync(IBrowserFile file, int limit, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream(limit, cancellationToken);
        using var output = new MemoryStream();
        await stream.CopyToAsync(output, cancellationToken);
        return output.ToArray();
    }
}
