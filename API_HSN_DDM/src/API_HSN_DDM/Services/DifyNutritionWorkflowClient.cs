using API_HSN_DDM.Configs;
using API_HSN_DDM.Contracts;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace API_HSN_DDM.Services;

public sealed class DifyNutritionWorkflowClient(HttpClient client, IOptions<DifyOptions> options)
    : INutritionWorkflowClient
{
    private const int MaxRequestBytes = 8 * 1024 * 1024;
    private const int MaxResponseBytes = 4 * 1024 * 1024;
    private readonly DifyOptions _options = options.Value;

    public async Task<NutritionWorkflowResult> RunAsync(
        NutritionWorkflowRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildBaseUri(out var baseUri))
            throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify workflow 尚未設定");
        // All workflows can carry private data, including recipe profiles and paired photos.
        if (!baseUri.IsLoopback || !string.IsNullOrEmpty(baseUri.UserInfo))
            throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "個人健康情境需要同機 Dify");
        if (!DifyWorkflowRouting.IsAllowed(request.WorkflowRoute))
            throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "workflow_route 不在允許清單");
        var keyName = DifyWorkflowRouting.KeyEnvironmentName(request.WorkflowRoute);
        var key = Environment.GetEnvironmentVariable(keyName);
        if (string.IsNullOrWhiteSpace(key))
            throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify workflow key 尚未設定");
        var path = string.IsNullOrWhiteSpace(_options.WorkflowPath) ? "/v1/workflows/run" : _options.WorkflowPath;
        if (!TryBuildEndpoint(baseUri, path, out var workflowUri))
            throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify workflow path 設定無效");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 600)));
        var operationToken = deadline.Token;
        var acceptsImages = !request.WorkflowRoute.Equals("healthy_recipes", StringComparison.OrdinalIgnoreCase);
        IReadOnlyList<string> foodFileIds;
        IReadOnlyList<string> leftoverFileIds;
        try
        {
            foodFileIds = acceptsImages
                ? await UploadFilesAsync(request.FoodImages, baseUri, key, operationToken) : [];
            leftoverFileIds = acceptsImages
                ? await UploadFilesAsync(request.LeftoverImages, baseUri, key, operationToken) : [];
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DifyWorkflowException(DifyWorkflowFailure.Timeout, "Dify workflow 逾時", ex);
        }
        var body = new
        {
            inputs = DifyWorkflowMapper.ToInputs(request, foodFileIds, leftoverFileIds),
            response_mode = "blocking",
            user = string.IsNullOrWhiteSpace(_options.User) ? "school-hsn" : _options.User
        };
        using var content = JsonContent.Create(body);
        byte[] requestBytes;
        try { requestBytes = await content.ReadAsByteArrayAsync(operationToken); }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DifyWorkflowException(DifyWorkflowFailure.Timeout, "Dify workflow 逾時", ex);
        }
        if (requestBytes.Length > MaxRequestBytes)
            throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify request 過大");

        using var message = new HttpRequestMessage(HttpMethod.Post, workflowUri)
        {
            Content = new ByteArrayContent(requestBytes)
        };
        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, operationToken);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DifyWorkflowException(DifyWorkflowFailure.Timeout, "Dify workflow 逾時", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify workflow 無法連線", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw StatusFailure(response.StatusCode, "workflow");
            string raw;
            try { raw = await BoundedHttpContentReader.ReadUtf8Async(response.Content, MaxResponseBytes, operationToken); }
            catch (ResponseTooLargeException ex)
            {
                throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify response 過大", ex);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException)
            {
                throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify workflow 回應中斷", ex);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new DifyWorkflowException(DifyWorkflowFailure.Timeout, "Dify workflow 逾時", ex);
            }
            return DifyWorkflowNormalizer.Normalize(raw);
        }
    }

    private bool TryBuildBaseUri(out Uri uri)
    {
        if (!Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out uri!)) return false;
        return uri.Scheme is "http" or "https";
    }

    private static bool TryBuildEndpoint(Uri baseUri, string path, out Uri? endpoint)
    {
        endpoint = null;
        return path.StartsWith('/') && !path.Contains("..", StringComparison.Ordinal)
            && Uri.TryCreate(baseUri, path, out endpoint)
            && endpoint.Scheme == baseUri.Scheme && endpoint.Host == baseUri.Host && endpoint.Port == baseUri.Port;
    }

    private async Task<IReadOnlyList<string>> UploadFilesAsync(
        IReadOnlyList<ImageInput> images,
        Uri baseUri,
        string key,
        CancellationToken cancellationToken)
    {
        if (images.Count == 0) return [];
        if (images.Count > 10) throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify 圖片數量超過上限");
        var path = string.IsNullOrWhiteSpace(_options.FileUploadPath) ? "/v1/files/upload" : _options.FileUploadPath;
        if (!TryBuildEndpoint(baseUri, path, out var uploadUri))
            throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify upload path 設定無效");
        var ids = new List<string>(images.Count);
        foreach (var image in images)
        {
            if (image.Bytes.Length == 0 || image.Bytes.Length > 12 * 1024 * 1024)
                throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify 圖片大小無效");
            using var form = new MultipartFormDataContent();
            var bytes = new ByteArrayContent(image.Bytes);
            bytes.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
            form.Add(bytes, "file", ImageInputValidator.SafeFileName(image.FileName));
            form.Add(new StringContent(string.IsNullOrWhiteSpace(_options.User) ? "school-hsn" : _options.User), "user");
            using var message = new HttpRequestMessage(HttpMethod.Post, uploadUri) { Content = form };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            HttpResponseMessage response;
            try
            {
                response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new DifyWorkflowException(DifyWorkflowFailure.Timeout, "Dify file upload 逾時", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify file upload 無法連線", ex);
            }
            using (response)
            {
                if (!response.IsSuccessStatusCode)
                    throw StatusFailure(response.StatusCode, "file upload");
                DifyUploadResponse? upload;
                try
                {
                    var raw = await BoundedHttpContentReader.ReadUtf8Async(response.Content, 1024 * 1024, cancellationToken);
                    upload = JsonSerializer.Deserialize<DifyUploadResponse>(raw,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
                catch (ResponseTooLargeException ex)
                {
                    throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify file upload 回應過大", ex);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "Dify file upload 回應中斷", ex);
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new DifyWorkflowException(DifyWorkflowFailure.Timeout, "Dify file upload 逾時", ex);
                }
                catch (JsonException ex)
                {
                    throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify file upload 回應無效", ex);
                }
                if (string.IsNullOrWhiteSpace(upload?.Id))
                    throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify file upload 回應無效");
                ids.Add(upload.Id);
            }
        }
        return ids;
    }

    private static DifyWorkflowException StatusFailure(System.Net.HttpStatusCode status, string operation) => status switch
    {
        System.Net.HttpStatusCode.BadRequest => new(DifyWorkflowFailure.InvalidRequest, $"Dify {operation} 請求無效"),
        System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden =>
            new(DifyWorkflowFailure.Authentication, $"Dify {operation} 驗證失敗"),
        System.Net.HttpStatusCode.TooManyRequests => new(DifyWorkflowFailure.RateLimited, $"Dify {operation} 過載"),
        _ when (int)status >= 500 => new(DifyWorkflowFailure.UpstreamError, $"Dify {operation} 上游失敗"),
        _ => new(DifyWorkflowFailure.InvalidRequest, $"Dify {operation} 請求被拒絕")
    };

    private sealed class DifyUploadResponse
    {
        public string? Id { get; set; }
    }
}
