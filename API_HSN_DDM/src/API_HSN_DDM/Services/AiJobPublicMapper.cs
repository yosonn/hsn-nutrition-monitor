using API_HSN_DDM.Dtos.Hsn;
using HSN.FoodSafety;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace API_HSN_DDM.Services;

public static class AiJobPublicMapper
{
    private const int MaxReportLength = 12_000;
    private sealed record RecipeResult(
        [property: JsonPropertyName("recipe_cards")] IReadOnlyList<RecipeCardDto>? Cards,
        [property: JsonPropertyName("recipe_note")] string? Note,
        [property: JsonPropertyName("recipe_cautions")] IReadOnlyList<FoodConflict>? Cautions);

    public static AiJobPublicDto ToPublic(AiJobDto job) => Map(job, history: false);

    private static AiJobPublicDto Map(AiJobDto job, bool history)
    {
        var recipe = job is { Status: "succeeded", JobType: "healthy_recipe_recommendation" } ? ExtractRecipe(job.ResultJson) : null;
        var trace = job.Status == "succeeded" || (history && job.ErrorCode == "stale_context")
            ? ExtractTrace(job.ResultJson) : default;
        return new()
        {
        JobId = job.JobId,
        JobType = job.JobType,
        EntityId = job.EntityId,
        Status = job.Status,
        AttemptCount = job.AttemptCount,
        MaxAttempts = job.MaxAttempts,
        AvailableAt = job.AvailableAt,
        ErrorCode = string.IsNullOrWhiteSpace(job.ErrorCode) ? null : job.ErrorCode,
        ErrorSummary = job.ErrorCode == "stale_context" ? "資料已更新，請重新建立分析" : null,
        ReportText = job.Status == "succeeded" ? ExtractReport(job.ResultJson) : null,
        SummaryText = job.Status == "succeeded" ? ExtractSummary(job.ResultJson) : null,
        AnalysisMode = trace.Mode,
        RequestedSourceCount = trace.Requested,
        VerifiedSourceCount = trace.Verified,
        RecipeCards = recipe?.Cards ?? [],
        RecipeNote = recipe?.Note,
        RecipeCautions = recipe?.Cautions ?? [],
        CreatedAt = job.CreatedAt,
        UpdatedAt = job.UpdatedAt,
        CompletedAt = job.CompletedAt
        };
    }

    public static AiJobPublicDto ToHistory(AiJobDto job)
    {
        var result = Map(job, history: true);
        if (job.JobType is not ("meal_analysis" or "daily_analysis")) return result;
        if (job.ErrorCode == "stale_context") result.ArchivedReport = ExtractReport(job.ResultJson);
        try
        {
            using var data = JsonDocument.Parse(job.InputJson);
            var root = data.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("context_json", out var context) ||
                context.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(context.GetString())) return result;
            using var snapshot = JsonDocument.Parse(context.GetString()!);
            if (snapshot.RootElement.ValueKind != JsonValueKind.Object) return result;
            var inputs = new Dictionary<string, string>();
            foreach (var (key,label) in new[] { ("allergens","過敏原"),("medications","用藥"),("diseases","慢性病"),("restrictions","飲食禁忌") })
            {
                if (!snapshot.RootElement.TryGetProperty(key,out var list) || list.ValueKind != JsonValueKind.Array) continue;
                var names = list.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString());
                var joined = string.Join("、", names);
                inputs[label] = joined.Length > 0 ? joined : "未登錄";
            }
            foreach (var (key,label,unit) in new[] { ("height","身高","cm"),("weight","體重","kg"),
                ("target_tee_kcal","熱量目標","kcal"),("target_protein_g","蛋白質目標","g"),("target_carbs_g","碳水目標","g"),
                ("target_fat_g","脂肪目標","g"),("target_sodium_mg","鈉目標","mg"),("target_fiber_g","纖維目標","g") })
                if (root.TryGetProperty(key,out var number) && number.ValueKind == JsonValueKind.Number)
                    inputs[label] = number.ToString() + " " + unit;
            if (inputs.Count > 0) result.AnalysisInputs = inputs;
        }
        catch (JsonException) { }
        return result;
    }

    private static (string? Mode, int? Requested, int? Verified) ExtractTrace(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 1024 * 1024) return default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("analysis_mode", out var mode)
                || mode.ValueKind != JsonValueKind.String || mode.GetString() is not ("local" or "dify" or "local_fallback"))
                return default;
            // Older results have no per-job retrieval audit. Never infer a verified hit from mode alone.
            if (mode.GetString() == "dify" && root.TryGetProperty("rag_requested_count", out var count)
                && count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var requested)
                && root.TryGetProperty("rag_evidence", out var evidence) && evidence.ValueKind == JsonValueKind.Array
                && requested >= evidence.GetArrayLength())
                return ("dify", requested, evidence.GetArrayLength());
            return (mode.GetString(), null, null);
        }
        catch (JsonException) { }
        return default;
    }

    private static RecipeResult? ExtractRecipe(string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson) || resultJson.Length > 1024 * 1024) return null;
        try { return JsonSerializer.Deserialize<RecipeResult>(resultJson); }
        catch (JsonException) { return null; }
    }

    private static string? ExtractSummary(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 1024 * 1024) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("summary_text", out var summary)
                && summary.ValueKind == JsonValueKind.String && summary.GetString() is { Length: > 0 and <= 250 } text
                ? text : null;
        }
        catch (JsonException) { return null; }
    }

    public static string? ExtractReport(string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson) || resultJson.Length > 1024 * 1024) return null;
        try
        {
            using var document = JsonDocument.Parse(resultJson);
            var report = FindReport(document.RootElement);
            if (string.IsNullOrWhiteSpace(report)) return null;
            return report.Length <= MaxReportLength ? report : report[..MaxReportLength];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? FindReport(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object) return null;
        if (node.TryGetProperty("report_text", out var report) && report.ValueKind == JsonValueKind.String)
            return report.GetString();
        if (node.TryGetProperty("result", out var result))
        {
            if (result.ValueKind == JsonValueKind.String) return result.GetString();
            var nested = FindReport(result);
            if (nested is not null) return nested;
        }
        if (node.TryGetProperty("data", out var data))
        {
            var nested = FindReport(data);
            if (nested is not null) return nested;
        }
        if (node.TryGetProperty("outputs", out var outputs)) return FindReport(outputs);
        return null;
    }
}
