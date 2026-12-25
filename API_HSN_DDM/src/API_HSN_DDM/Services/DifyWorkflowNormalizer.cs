using API_HSN_DDM.Contracts;
using System.Text.Json;

namespace API_HSN_DDM.Services;

public static class DifyWorkflowNormalizer
{
    private static readonly JsonDocumentOptions ParseOptions = new() { AllowDuplicateProperties = false };

    public static NutritionWorkflowResult Normalize(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 4 * 1024 * 1024)
            throw Invalid();
        try
        {
            using var document = JsonDocument.Parse(raw, ParseOptions);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw Invalid();
            var wrapped = root.TryGetProperty("data", out var data);
            var envelope = wrapped ? data : root;
            if (envelope.ValueKind != JsonValueKind.Object || (wrapped && root.TryGetProperty("outputs", out _)))
                throw Invalid();
            RequireSucceeded(envelope);
            if (wrapped && root.TryGetProperty("status", out _)) RequireSucceeded(root);
            else if (wrapped && HasError(root)) throw Invalid();
            var errors = new List<string>();
            ReadValidationErrors(root, errors);
            if (wrapped) ReadValidationErrors(envelope, errors);
            var outputs = envelope.TryGetProperty("outputs", out var value) ? value : default;
            if (outputs.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
                throw Invalid();
            if (outputs.ValueKind == JsonValueKind.String)
            {
                var text = outputs.GetString() ?? "";
                if (text.TrimStart().StartsWith("{"))
                {
                    using var nested = JsonDocument.Parse(text, ParseOptions);
                    outputs = nested.RootElement.Clone();
                }
                else return new NutritionWorkflowResult { ReportText = text, RunId = ReadRunId(root), ValidationErrors = errors };
            }
            if (outputs.ValueKind != JsonValueKind.Object) throw Invalid();
            ReadValidationErrors(outputs, errors);
            var report = ReadString(outputs, "report_text") ?? ReadString(outputs, "reportText");
            report ??= ReadDisplayText(outputs, "text");
            var resultNode = outputs.TryGetProperty("result", out var result) ? result : default;
            if (resultNode.ValueKind == JsonValueKind.String)
            {
                var resultText = resultNode.GetString();
                if (!string.IsNullOrWhiteSpace(resultText) && LooksLikeJson(resultText))
                {
                    using var nested = JsonDocument.Parse(resultText, ParseOptions);
                    resultNode = nested.RootElement.Clone();
                    report ??= ReadString(resultNode, "report_text") ?? ReadDisplayText(resultNode, "text");
                }
                else report ??= resultText;
            }
            var canonicalRoot = resultNode.ValueKind == JsonValueKind.Object ? resultNode : outputs;
            ReadValidationErrors(resultNode, errors);
            var recipeOrder = ReadRecipeOrder(outputs, errors);
            return new NutritionWorkflowResult
            {
                SchemaVersion = ReadString(canonicalRoot, "schema_version") ?? "1.0",
                ValidationErrors = errors,
                DailyTotal = CloneOrNull(canonicalRoot, "daily_total"),
                NutritionTotal = CloneOrNull(canonicalRoot, "nutrition_total"),
                TargetComparison = CloneOrNull(canonicalRoot, "target_comparison"),
                Meals = ReadElementArray(canonicalRoot, "meals"),
                RagEvidence = ReadElementArray(outputs.TryGetProperty("rag_evidence", out _) ? outputs : canonicalRoot, "rag_evidence"),
                ReportText = report ?? ReadString(canonicalRoot, "report_text"),
                RecipeOrder = recipeOrder,
                Citations = ReadElementArray(canonicalRoot, "citations"),
                RunId = ReadRunId(root)
            };
        }
        catch (DifyWorkflowException) { throw; }
        catch (JsonException ex) { throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse, "Dify workflow 回應格式無效", ex); }
    }

    private static void RequireSucceeded(JsonElement envelope)
    {
        if (ReadString(envelope, "status") is not { } status) throw Invalid();
        if (status != "succeeded" || HasError(envelope))
            throw new DifyWorkflowException(DifyWorkflowFailure.UpstreamError, "Dify workflow 未成功");
    }

    private static bool HasError(JsonElement node) =>
        node.TryGetProperty("error", out var error) && error.ValueKind != JsonValueKind.Null
        && (error.ValueKind != JsonValueKind.String || !string.IsNullOrWhiteSpace(error.GetString()));

    private static void ReadValidationErrors(JsonElement root, List<string> errors)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("validation_errors", out var list)) return;
        if (list.ValueKind != JsonValueKind.Array) throw Invalid();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString())) throw Invalid();
            errors.Add(item.GetString()!);
        }
    }

    private static IReadOnlyList<string> ReadRecipeOrder(JsonElement outputs, List<string> errors)
    {
        if (!outputs.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String
            || text.GetString() is not { } json || !json.TrimStart().StartsWith('{')) return [];
        using var doc = JsonDocument.Parse(json, ParseOptions);
        ReadValidationErrors(doc.RootElement, errors);
        if (!doc.RootElement.TryGetProperty("recipes", out var recipes) || recipes.ValueKind != JsonValueKind.Array)
            return [];
        return recipes.EnumerateArray().Take(12).Select(row => ReadString(row, "title") ?? "").ToArray();
    }

    private static string? ReadRunId(JsonElement root) =>
        ReadString(root, "workflow_run_id")
        ?? (root.TryGetProperty("data", out var data) ? ReadString(data, "id") : null);

    private static string? ReadString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? ReadDisplayText(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (LooksLikeJson(text))
            {
                try
                {
                    using var nested = JsonDocument.Parse(text, ParseOptions);
                    return RecipeReport(nested.RootElement) ?? throw Invalid();
                }
                catch (JsonException ex)
                {
                    throw new DifyWorkflowException(DifyWorkflowFailure.InvalidResponse,
                        "Dify workflow 回應格式無效", ex);
                }
            }
            return text;
        }
        return RecipeReport(value);
    }

    private static string? RecipeReport(JsonElement root)
    {
        var recipes = root.ValueKind == JsonValueKind.Array
            ? root
            : root.ValueKind == JsonValueKind.Object && root.TryGetProperty("recipes", out var nested)
                ? nested : default;
        if (recipes.ValueKind != JsonValueKind.Array || recipes.GetArrayLength() == 0) return null;
        var lines = new List<string>();
        var number = 0;
        foreach (var recipe in recipes.EnumerateArray().Take(5))
        {
            if (recipe.ValueKind != JsonValueKind.Object) throw Invalid();
            var title = ReadString(recipe, "title") ?? ReadString(recipe, "name");
            var ingredients = ReadRequiredStrings(recipe, "ingredients");
            var steps = ReadRequiredStrings(recipe, "steps");
            if (string.IsNullOrWhiteSpace(title) || ingredients.Count == 0 || steps.Count == 0)
                throw Invalid();
            lines.Add($"{++number}. {title.Trim()}");
            lines.Add($"   食材：{string.Join("、", ingredients)}");
            lines.Add($"   步驟：{string.Join(" ", steps.Select((step, index) => $"{index + 1}. {step}"))}");
            lines.Add($"   營養：{NutritionText(recipe)}");
            var suitable = ReadString(recipe, "why_suitable");
            if (!string.IsNullOrWhiteSpace(suitable)) lines.Add($"   適用說明：{suitable.Trim()}");
            var precautions = ReadOptionalStrings(recipe, "precautions");
            if (precautions.Count > 0) lines.Add($"   注意事項：{string.Join("、", precautions)}");
        }
        return number == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    private static bool LooksLikeJson(string value)
    {
        var trimmed = value.TrimStart();
        return trimmed.StartsWith('{') || trimmed.StartsWith('[');
    }

    private static IReadOnlyList<string> ReadRequiredStrings(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()?.Trim()).Where(item => !string.IsNullOrWhiteSpace(item))
                .Select(item => item!).Take(20).ToArray()
            : [];

    private static IReadOnlyList<string> ReadOptionalStrings(JsonElement root, string name) =>
        ReadRequiredStrings(root, name);

    private static string NutritionText(JsonElement recipe)
    {
        if (!recipe.TryGetProperty("nutrition", out var nutrition) || nutrition.ValueKind != JsonValueKind.Object)
            return "未知";
        var fields = new (string Key, string Label)[]
        {
            ("calories_kcal", "熱量 kcal"), ("protein_g", "蛋白質 g"),
            ("carbohydrate_g", "碳水 g"), ("fat_g", "脂肪 g"),
            ("sodium_mg", "鈉 mg"), ("fiber_g", "纖維 g")
        };
        var values = new List<string>();
        foreach (var (key, label) in fields)
        {
            if (!nutrition.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null)
            {
                values.Add($"{label} 未知");
                continue;
            }
            if (value.ValueKind != JsonValueKind.Number
                || !value.TryGetDecimal(out var number)
                || number < 0)
                throw Invalid();
            var display = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            values.Add($"{label} {display}");
        }
        return string.Join("、", values);
    }

    private static IReadOnlyList<JsonElement> ReadElementArray(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(x => x.Clone()).ToArray()
            : [];

    private static JsonElement? CloneOrNull(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value)
            ? value.Clone() : null;

    private static DifyWorkflowException Invalid() =>
        new(DifyWorkflowFailure.InvalidResponse, "Dify workflow 回應格式無效");
}
