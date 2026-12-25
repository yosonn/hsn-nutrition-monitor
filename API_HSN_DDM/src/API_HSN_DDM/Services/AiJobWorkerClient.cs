using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using System.Net.Http.Json;
using System.Text.Json;

namespace API_HSN_DDM.Services;

public sealed class AiJobWorkerClient(HttpClient client, ILogger<AiJobWorkerClient> logger) : IAiJobWorkerClient
{
    private readonly string? _workerKey = Environment.GetEnvironmentVariable("HSN_WORKER_KEY");

    public async Task<AiJobDto?> ClaimAsync(
        string workerId,
        IReadOnlyList<string> supportedJobTypes,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_workerKey)) return null;
        return await SendAsync<AiJobDto>("/jobs/worker/claim", new
        {
            workerId,
            leaseSeconds = 120,
            supportedJobTypes
        }, cancellationToken);
    }

    public async Task<bool> CompleteAsync(Guid jobId, string workerId, int attempt, string resultJson, CancellationToken cancellationToken) =>
        await SendSuccessAsync("/jobs/worker/complete", new { jobId, workerId, attempt, resultJson }, cancellationToken);

    public Task<LabelWorkImage?> GetLabelImageAsync(Guid jobId, string workerId, int attempt, CancellationToken cancellationToken) =>
        SendAsync<LabelWorkImage>("/nutrition-products/worker/label-image", new { jobId, workerId, attempt }, cancellationToken);

    public Task<bool> SaveLabelDraftAsync(object draft, CancellationToken cancellationToken) =>
        SendSuccessAsync("/nutrition-products/worker/save-label-draft", draft, cancellationToken);

    public async Task<bool> RenewAsync(Guid jobId, string workerId, int attempt, CancellationToken cancellationToken) =>
        await SendSuccessAsync("/jobs/worker/renew", new
        {
            jobId,
            workerId,
            attempt,
            leaseSeconds = 120
        }, cancellationToken);

    public async Task<bool> FailAsync(
        Guid jobId,
        string workerId,
        int attempt,
        bool retryable,
        string errorCode,
        string errorMessage,
        CancellationToken cancellationToken) =>
        await SendSuccessAsync("/jobs/worker/fail", new { jobId, workerId, attempt, retryable, errorCode, errorMessage }, cancellationToken);

    private async Task<bool> SendSuccessAsync(string path, object body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_workerKey)) return false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.TryAddWithoutValidation("X-HSN-Worker-Key", _workerKey);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.Conflict)
                logger.LogWarning("AI worker {Route} returned HTTP {Status}", path, (int)response.StatusCode);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("AI worker request timeout");
            return false;
        }
        catch (Exception ex)
        {
            logger.LogWarning("AI worker request failed: {ExceptionType}", ex.GetType().Name);
            return false;
        }
    }

    private async Task<T?> SendAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_workerKey)) return default;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = JsonContent.Create(body)
            };
            request.Headers.TryAddWithoutValidation("X-HSN-Worker-Key", _workerKey);
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NoContent) return default;
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI worker {Route} returned HTTP {Status}", path, (int)response.StatusCode);
                return default;
            }
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("AI worker request timeout");
            return default;
        }
        catch (Exception ex)
        {
            logger.LogWarning("AI worker request failed: {ExceptionType}", ex.GetType().Name);
            return default;
        }
    }
}
