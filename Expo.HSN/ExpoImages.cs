using System.Buffers.Binary;
using API_HSN_DDM.Services;
using SkiaSharp;

namespace Expo.HSN;

internal static class ExpoImages
{
    public const int Limit = 4 * 1024 * 1024;
    public static readonly (string Id, string Name, string Set)[] Gallery =
    [
        ("chicken","滷雞腿便當","01"), ("fish","烤鯖魚定食","04"),
        ("noodles","紅燒牛肉麵","02"), ("dumplings","水餃與酸辣湯","06")
    ];

    public static void Prepare(string folder, string output)
    {
        Directory.CreateDirectory(output);
        foreach(var (id,_,set) in Gallery)
        {
            WritePair(Directory.EnumerateFiles(folder, set+"-*-01-餐前.png").Single(),id);
            // Older packs contained only the first photo. Keep the existing gallery working.
            var after=Directory.EnumerateFiles(folder, set+"-*-02-餐後.png").SingleOrDefault();
            if(after!=null)WritePair(after,id+"-after");
        }
        void WritePair(string file,string id)
        {
            var raw = File.ReadAllBytes(file);
            if (!ImageInputValidator.IsSupportedImage(raw, "image/png") || raw.Length > Limit)
                throw new InvalidDataException("展示原圖必須是 4 MB 以內的 PNG。");
            var clean = CleanGalleryPng(raw);
            // The JPEG is only for the gallery UI. Never run inference on that preview.
            File.WriteAllBytes(Path.Combine(output,id+".jpg"), Reencode(clean));
            File.WriteAllBytes(Path.Combine(output,id+".png"), clean);
        }
    }

    static byte[] CleanGalleryPng(byte[] raw)
    {
        // Preserve the compressed scanlines, discard auxiliary metadata. Only our
        // four upright, static, validated source PNGs enter --samples.
        using var dst = new MemoryStream();
        dst.Write(raw, 0, 8);
        for (int i=8; i<raw.Length;)
        {
            var length=BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(i))+12;
            var type=System.Text.Encoding.ASCII.GetString(raw,i+4,4);
            if(type is "IHDR" or "PLTE" or "tRNS" or "IDAT" or "IEND" or "sRGB" or "gAMA" or "cHRM")
                dst.Write(raw,i,length);
            else if(type is "eXIf" or "acTL") throw new InvalidDataException("請使用已轉正的靜態 PNG 範例。");
            i+=length;
        }
        return dst.ToArray();
    }

    public static bool HasAfter(string id) => Gallery.Any(x=>x.Id==id) &&
        File.Exists(Path.Combine(AppContext.BaseDirectory,"samples",id+"-after.png")) &&
        File.Exists(Path.Combine(AppContext.BaseDirectory,"samples",id+"-after.jpg"));

    public static Task<byte[]> ReadSampleAsync(string id, CancellationToken token, bool after=false)
    {
        if (!Gallery.Any(x => x.Id == id)) throw new InvalidDataException();
        if(after && !HasAfter(id))throw new InvalidDataException();
        var source=Path.Combine(AppContext.BaseDirectory,"samples",id+(after?"-after":""));
        // Older, JPEG-only exhibition packs can still be opened without a re-export.
        return File.ReadAllBytesAsync(File.Exists(source+".png") ? source+".png" : source+".jpg",token);
    }

    // Verify the full image before handing its original compressed pixels to local
    // Foodnet. Decode limits also apply to callers that bypass the phone UI.
    static SKBitmap Decode(byte[] input, out SKEncodedOrigin origin)
    {
        if (input.Length is < 32 or > Limit || !ImageInputValidator.TryDetectContentType(input, out _))
            throw new InvalidDataException();
        using var data=SKData.CreateCopy(input);
        using var codec=SKCodec.Create(data) ?? throw new InvalidDataException();
        if(codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp)
            || codec.FrameCount>1) throw new InvalidDataException();
        int w=codec.Info.Width,h=codec.Info.Height;
        if(w<32||h<32||w>6000||h>6000||(long)w*h>16_777_216) throw new InvalidDataException();
        origin=codec.EncodedOrigin;
        var bitmap=new SKBitmap(new SKImageInfo(w,h,SKColorType.Bgra8888,SKAlphaType.Premul));
        try
        {
            if(codec.GetPixels(bitmap.Info,bitmap.GetPixels())!=SKCodecResult.Success)throw new InvalidDataException();
            return bitmap;
        }
        catch { bitmap.Dispose();throw; }
    }

    public static byte[] ForVision(byte[] input)
    {
        using var decoded = Decode(input, out _);
        return input;
    }

    // Only the consented photo for the diary and public gallery thumbnails use
    // this metadata-free JPEG. Its pixels are never used for meal recognition.
    public static byte[] Reencode(byte[] input)
    {
        using var bitmap=Decode(input, out var origin);
        var flip=origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or
            SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var w=bitmap.Width;
        var h=bitmap.Height;
        var scale=Math.Min(1f,2048f/Math.Max(w,h));
        var size=new SKImageInfo((int)Math.Round((flip?h:w)*scale),(int)Math.Round((flip?w:h)*scale),
            SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var copy=new SKBitmap(size);
        using(var canvas=new SKCanvas(copy))
        {
            canvas.Clear(SKColors.White);
            canvas.Translate(size.Width/2f,size.Height/2f);
            if(origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomLeft or
                SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom) canvas.Scale(-1,1);
            canvas.RotateDegrees(origin switch {
                SKEncodedOrigin.BottomLeft or SKEncodedOrigin.BottomRight => 180,
                SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop => 90,
                SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom => 270,
                _ => 0
            });
            canvas.Scale(scale,scale);
            using var picture=SKImage.FromBitmap(bitmap);
            canvas.DrawImage(picture,-w/2f,-h/2f,new SKSamplingOptions(SKFilterMode.Linear));
        }
        foreach(var quality in new[]{94,82,70})
        {
            using var encoded=copy.Encode(SKEncodedImageFormat.Jpeg,quality);
            if(encoded is { Size: > 0 and <= Limit }) return encoded.ToArray();
        }
        throw new InvalidDataException();
    }
}

