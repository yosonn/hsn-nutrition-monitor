using System.Buffers.Binary;

namespace HSN.Photos;

public static class MealPhotoFormat
{
    public const int MaxBytes = 12 * 1024 * 1024;
    private const long MaxPixels = 120_000_000;
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static string? Detect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > MaxBytes) return null;
        if (bytes.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return IsJpeg(bytes) ? "image/jpeg" : null;
        if (bytes.StartsWith(PngSignature)) return IsPng(bytes) ? "image/png" : null;
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
            return IsWebp(bytes) ? "image/webp" : null;
        return null;
    }

    // Check container framing during persistence. The recognition provider also decodes images before inference.
    private static bool IsJpeg(ReadOnlySpan<byte> bytes)
    {
        var frame = false;
        for (var offset = 2; offset + 3 < bytes.Length;)
        {
            if (bytes[offset++] != 0xFF) return false;
            while (offset < bytes.Length && bytes[offset] == 0xFF) offset++;
            if (offset + 2 >= bytes.Length) return false;
            var marker = bytes[offset++];
            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes[offset..]);
            if (length < 2 || length > bytes.Length - offset) return false;
            var segment = bytes.Slice(offset, length);
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (length < 11 || !DimensionsFit(BinaryPrimitives.ReadUInt16BigEndian(segment[5..]),
                    BinaryPrimitives.ReadUInt16BigEndian(segment[3..]))) return false;
                frame = true;
            }
            offset += length;
            if (marker == 0xDA) return frame && bytes[offset..].IndexOf(new byte[] { 0xFF, 0xD9 }) > 0;
            if (marker is 0 or 0xD8 or 0xD9) return false;
        }
        return false;
    }

    private static bool IsPng(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 45 || BinaryPrimitives.ReadUInt32BigEndian(bytes[8..]) != 13 ||
            !bytes[12..16].SequenceEqual("IHDR"u8) ||
            !DimensionsFit(BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]), BinaryPrimitives.ReadUInt32BigEndian(bytes[20..])))
            return false;
        var imageData = false;
        for (var offset = 33; offset <= bytes.Length - 12;)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]);
            if (length > bytes.Length - offset - 12) return false;
            var type = bytes.Slice(offset + 4, 4);
            offset += 12 + (int)length;
            if (type.SequenceEqual("IDAT"u8) && length > 0) imageData = true;
            if (type.SequenceEqual("IEND"u8)) return imageData && length == 0 && offset == bytes.Length;
        }
        return false;
    }

    private static bool IsWebp(ReadOnlySpan<byte> bytes)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]) != bytes.Length - 8) return false;
        var imageData = false;
        var offset = 12;
        while (offset <= bytes.Length - 8)
        {
            var length = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(offset + 4)..]);
            var padded = length + (length & 1L);
            if (padded > bytes.Length - offset - 8) return false;
            var type = bytes.Slice(offset, 4);
            var payload = bytes.Slice(offset + 8, (int)length);
            if (type.SequenceEqual("VP8X"u8) && (length != 10 || !DimensionsFit(1L + ReadUInt24(payload[4..]), 1L + ReadUInt24(payload[7..]))))
                return false;
            if (type.SequenceEqual("VP8 "u8) && length > 10 && payload[3..6].SequenceEqual(new byte[] { 0x9D, 0x01, 0x2A }))
                imageData |= DimensionsFit(BinaryPrimitives.ReadUInt16LittleEndian(payload[6..]) & 0x3FFF,
                    BinaryPrimitives.ReadUInt16LittleEndian(payload[8..]) & 0x3FFF);
            if (type.SequenceEqual("VP8L"u8) && length > 5 && payload[0] == 0x2F)
            {
                var dimensions = BinaryPrimitives.ReadUInt32LittleEndian(payload[1..]);
                imageData |= DimensionsFit(1 + (dimensions & 0x3FFF), 1 + ((dimensions >> 14) & 0x3FFF));
            }
            if (type.SequenceEqual("ANMF"u8) && length > 24)
                imageData |= DimensionsFit(1L + ReadUInt24(payload[6..]), 1L + ReadUInt24(payload[9..]));
            offset += 8 + (int)padded;
        }
        return imageData && offset == bytes.Length;
    }

    private static int ReadUInt24(ReadOnlySpan<byte> bytes) => bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);

    private static bool DimensionsFit(long width, long height) =>
        width > 0 && height > 0 && width <= MaxPixels / height;
}
