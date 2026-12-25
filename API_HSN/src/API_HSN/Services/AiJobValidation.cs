using API_HSN.Dtos;
using System.Text;
using System.Text.Json;

namespace API_HSN.Services;

public static class AiJobValidation
{
    public const int MaxInputBytes = 256 * 1024;
    public const int MaxResultBytes = 1024 * 1024;
    public static readonly IReadOnlySet<string> AllowedJobTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "contract_fake", "photo_recognition", "daily_analysis", "meal_analysis",
        "nutrition_label_recognition", "healthy_recipe_recommendation"
    };

    public static string? Enqueue(AiJobEnqueueRequestDto request)
    {
        if (!AllowedJobTypes.Contains(request.JobType?.Trim() ?? "")) return "jobType 不在允許清單";
        if (!JsonWithin(request.InputJson, MaxInputBytes)) return "inputJson 必須是有效 JSON 且不超過 256 KB";
        if (string.IsNullOrWhiteSpace(request.InputVersion) || request.InputVersion.Length > 40) return "inputVersion 長度無效";
        if (request.EntityId?.Length > 100) return "entityId 長度無效";
        if (request.PersonalizationFingerprint?.Length > 128) return "personalizationFingerprint 長度無效";
        if (request.MaxAttempts is < 1 or > 10) return "maxAttempts 必須介於 1 至 10";
        return null;
    }

    public static string? WorkerClaim(AiJobWorkerClaimRequestDto request)
    {
        if (!WorkerId(request.WorkerId)) return "workerId 長度無效";
        if (request.SupportedJobTypes is null || request.SupportedJobTypes.Count == 0) return "supportedJobTypes 不可為空";
        if (request.SupportedJobTypes.Any(x => !AllowedJobTypes.Contains(x))) return "supportedJobTypes 含不允許 job type";
        return null;
    }

    public static string? Lease(AiJobLeaseRequestDto request) =>
        !WorkerId(request.WorkerId) ? "workerId 長度無效" : request.Attempt < 1 ? "attempt 必須大於 0" : null;

    public static string? Complete(AiJobCompleteRequestDto request) =>
        Lease(new AiJobLeaseRequestDto { WorkerId = request.WorkerId, Attempt = request.Attempt })
        ?? (!JsonWithin(request.ResultJson, MaxResultBytes) ? "resultJson 必須是有效 JSON 且不超過 1 MB" : null);

    public static string? Fail(AiJobFailRequestDto request) =>
        Lease(new AiJobLeaseRequestDto { WorkerId = request.WorkerId, Attempt = request.Attempt });

    public static bool JsonWithin(string? value, int maxBytes)
    {
        if (string.IsNullOrWhiteSpace(value) || Encoding.UTF8.GetByteCount(value) > maxBytes) return false;
        try { using var _ = JsonDocument.Parse(value); return true; }
        catch (JsonException) { return false; }
    }

    private static bool WorkerId(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 100;
}
