namespace API_HSN_DDM.Services;

public enum ImageRecognitionFailure
{
    Unavailable,
    Timeout,
    Authentication,
    InvalidRequest,
    RateLimited,
    UpstreamError,
    InvalidResponse,
    NoFood,
    UnreadableImage
}

public sealed class ImageRecognitionException(ImageRecognitionFailure failure, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ImageRecognitionFailure Failure { get; } = failure;
}

public static class ImageRecognitionErrorMapping
{
    public static int ToHttpStatus(ImageRecognitionFailure failure) => failure switch
    {
        ImageRecognitionFailure.Unavailable => 503,
        ImageRecognitionFailure.Timeout => 504,
        ImageRecognitionFailure.RateLimited => 429,
        ImageRecognitionFailure.InvalidResponse => 502,
        ImageRecognitionFailure.NoFood => 422,
        ImageRecognitionFailure.UnreadableImage => 415,
        _ => 502
    };
}
