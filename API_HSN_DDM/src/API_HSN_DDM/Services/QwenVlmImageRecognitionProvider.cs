using API_HSN_DDM.Configs;
using API_HSN_DDM.Contracts;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace API_HSN_DDM.Services;

public sealed class QwenVlmImageRecognitionProvider(HttpClient client, IOptions<QwenVlmOptions> options)
    : IImageRecognitionProvider
{
    private readonly QwenVlmOptions _options = options.Value;

    public async Task<ImageRecognitionResult> RecognizeAsync(ImageInput input, CancellationToken cancellationToken = default)
    {
        if (input.Bytes.Length == 0 || input.Bytes.Length > QwenVlmLimits.MaxImageBytes)
            throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "圖片大小無效");
        if (!TryBuildBaseUri(out var baseUri))
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "AI 辨識服務尚未設定");
        if (!_options.Mode.Equals("legacy_predict", StringComparison.OrdinalIgnoreCase)
            && !_options.Mode.Equals("openai_compatible", StringComparison.OrdinalIgnoreCase))
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "AI 辨識模式未設定");
        if (!IsSupportedApiKeyHeader(_options.ApiKeyHeader))
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "AI 辨識驗證標頭設定無效");
        if (_options.Mode.Equals("openai_compatible", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(_options.Model))
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "OpenAI-compatible model 尚未設定");

        var path = string.IsNullOrWhiteSpace(_options.PredictPath)
            ? (_options.Mode.Equals("openai_compatible", StringComparison.OrdinalIgnoreCase) ? "/v1/chat/completions" : "/predict")
            : _options.PredictPath;
        if (!path.StartsWith('/') || path.Contains("://", StringComparison.Ordinal)
            || path.Contains("..", StringComparison.Ordinal))
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "AI 辨識路徑設定無效");
        var endpoint = new Uri(baseUri, path.StartsWith('/') ? path : "/" + path);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        AddApiKey(request);
        request.Content = _options.Mode.Equals("openai_compatible", StringComparison.OrdinalIgnoreCase)
            ? BuildOpenAiContent(input)
            : BuildLegacyContent(input);

        var raw = await SendAsync(request,
            baseUri.IsLoopback && _options.Mode.Equals("legacy_predict", StringComparison.OrdinalIgnoreCase),
            cancellationToken);
        return QwenVlmResponseNormalizer.Normalize(raw);
    }

    public async Task<LeftoverVisionResult> CompareLeftoverAsync(
        ImageInput before, ImageInput after, IReadOnlyList<string> ingredients, CancellationToken cancellationToken)
    {
        if (!TryBuildBaseUri(out var baseUri) || !baseUri.IsLoopback ||
            !_options.Mode.Equals("legacy_predict", StringComparison.OrdinalIgnoreCase) ||
            !IsSupportedApiKeyHeader(_options.ApiKeyHeader))
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "剩食照片比對服務尚未設定");

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "/predict-leftover"));
        AddApiKey(request);
        using var content = new MultipartFormDataContent();
        AddImage(content, "before", before);
        AddImage(content, "after", after);
        content.Add(new StringContent(JsonSerializer.Serialize(ingredients)), "foods");
        request.Content = content;

        var raw = await SendAsync(request, localFoodnet: true, cancellationToken);
        try
        {
            var result = JsonSerializer.Deserialize<LeftoverVisionResult>(raw, JsonSerializerOptions.Web);
            if (result is { Status: "estimated", RemainingPercent: >= 0 and <= 100 } ||
                result is { Status: "different" or "uncertain", RemainingPercent: null })
                return result;
        }
        catch (JsonException)
        {
            // A malformed inference is unavailable and must not be treated as a match.
        }
        throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "剩食照片比對回應無效");
    }

    private async Task<string> SendAsync(HttpRequestMessage request, bool localFoodnet, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 600)));
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ImageRecognitionException(ImageRecognitionFailure.Timeout, "AI 辨識服務逾時", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "AI 辨識服務無法連線", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw StatusFailure(response.StatusCode, localFoodnet);
            try { return await BoundedHttpContentReader.ReadUtf8Async(response.Content, QwenVlmLimits.MaxResponseBytes, timeout.Token); }
            catch (ResponseTooLargeException ex)
            {
                throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "AI 回應過大", ex);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ImageRecognitionException(ImageRecognitionFailure.Timeout, "AI 辨識服務逾時", ex);
            }
        }
    }

    private static ImageRecognitionException StatusFailure(System.Net.HttpStatusCode status, bool localFoodnet) => status switch
    {
        System.Net.HttpStatusCode.BadRequest => new(ImageRecognitionFailure.InvalidRequest, "AI 辨識請求無效"),
        System.Net.HttpStatusCode.UnsupportedMediaType when localFoodnet =>
            new(ImageRecognitionFailure.UnreadableImage, "無法讀取照片檔案"),
        System.Net.HttpStatusCode.UnprocessableEntity when localFoodnet =>
            new(ImageRecognitionFailure.NoFood, "照片中找不到可辨識的食物"),
        System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden =>
            new(ImageRecognitionFailure.Authentication, "AI 辨識服務驗證失敗"),
        System.Net.HttpStatusCode.TooManyRequests => new(ImageRecognitionFailure.RateLimited, "AI 辨識服務過載"),
        System.Net.HttpStatusCode.ServiceUnavailable => new(ImageRecognitionFailure.Unavailable, "AI 辨識服務暫時無法使用"),
        System.Net.HttpStatusCode.GatewayTimeout => new(ImageRecognitionFailure.Timeout, "AI 辨識服務逾時"),
        _ when (int)status >= 500 => new(ImageRecognitionFailure.UpstreamError, "AI 辨識上游失敗"),
        _ => new(ImageRecognitionFailure.InvalidRequest, "AI 辨識請求被拒絕")
    };

    private bool TryBuildBaseUri(out Uri uri)
    {
        if (!Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out uri!)) return false;
        return uri.Scheme is "http" or "https";
    }

    private void AddApiKey(HttpRequestMessage request)
    {
        var key = Environment.GetEnvironmentVariable("QWENVLM_API_KEY");
        if (string.IsNullOrWhiteSpace(key)) return;

        if (_options.ApiKeyHeader.Trim().Equals("x-api-key", StringComparison.OrdinalIgnoreCase))
            request.Headers.TryAddWithoutValidation("x-api-key", key);
        else
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    private static bool IsSupportedApiKeyHeader(string? header) =>
        string.Equals(header?.Trim(), "Bearer", StringComparison.OrdinalIgnoreCase)
        || string.Equals(header?.Trim(), "x-api-key", StringComparison.OrdinalIgnoreCase);

    private static HttpContent BuildLegacyContent(ImageInput input)
    {
        var content = new MultipartFormDataContent();
        AddImage(content, "image", input);
        return content;
    }

    private static void AddImage(MultipartFormDataContent content, string name, ImageInput input)
    {
        var image = new ByteArrayContent(input.Bytes);
        image.Headers.ContentType = new MediaTypeHeaderValue(input.ContentType);
        content.Add(image, name, ImageInputValidator.SafeFileName(input.FileName));
    }

    private HttpContent BuildOpenAiContent(ImageInput input)
    {
        var dataUrl = $"data:{input.ContentType};base64,{Convert.ToBase64String(input.Bytes)}";
        var payload = new
        {
            model = _options.Model,
            messages = new[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "text",
                            text = """
                                請辨識圖片中的食物，僅回傳一個 JSON object，不要 Markdown 或額外文字。
                                Schema:
                                {
                                  "schema_version": "1.0",
                                  "food_name": "string",
                                  "ingredients": ["string"],
                                  "food_weight_g": number|null,
                                  "nutrition": {
                                    "calories_kcal": number|null,
                                    "protein_g": number|null,
                                    "carbs_g": number|null,
                                    "fat_g": number|null,
                                    "sodium_mg": number|null,
                                    "fiber_g": number|null
                                  },
                                  "confidence": number|null,
                                  "warnings": ["string"],
                                  "needs_manual_review": boolean
                                }
                                food_weight_g 是圖中整份可食食物的總重量。nutrition 六項是這整份食物的總營養，不是每 100 g。
                                數值必須為非負數，confidence 必須介於 0 與 1。不知道的數值填 null，不可猜測或填 0。
                                有任何缺失、不確定或需人工確認時，請在 warnings 說明並設 needs_manual_review=true。
                                """
                        },
                        new { type = "image_url", image_url = new { url = dataUrl } }
                    }
                }
            },
            temperature = 0
        };
        return JsonContent.Create(payload);
    }
}

public sealed record LeftoverVisionResult(string Status, int? RemainingPercent,
    IReadOnlyList<decimal?>? ComponentPercents = null, IReadOnlyList<bool>? ObservedComponents = null);
