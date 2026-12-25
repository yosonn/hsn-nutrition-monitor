using System.Buffers;
using System.Text;

namespace API_HSN_DDM.Services;

public sealed class ResponseTooLargeException : Exception { }

public static class BoundedHttpContentReader
{
    public static async Task<string> ReadUtf8Async(
        HttpContent content,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maxBytes) throw new ResponseTooLargeException();
        await using var source = await content.ReadAsStreamAsync(cancellationToken);
        using var destination = new MemoryStream(Math.Min(maxBytes, 64 * 1024));
        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        try
        {
            while (true)
            {
                var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                if (read == 0) break;
                if (destination.Length + read > maxBytes) throw new ResponseTooLargeException();
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
            return Encoding.UTF8.GetString(destination.GetBuffer(), 0, checked((int)destination.Length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
