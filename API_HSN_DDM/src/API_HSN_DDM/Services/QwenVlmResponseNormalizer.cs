using API_HSN_DDM.Contracts;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace API_HSN_DDM.Services;

public static class QwenVlmResponseNormalizer
{
    private static readonly string[] FoodAliases = ["food_name", "foodName", "類別", "category", "name"];
    private static readonly string[] IngredientAliases = ["ingredients", "食材"];
    private static readonly Regex NumberRegex = new(@"(?<!\d)[-+]?\d+(?:\.\d+)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static ImageRecognitionResult Normalize(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || System.Text.Encoding.UTF8.GetByteCount(raw) > QwenVlmLimits.MaxResponseBytes)
            throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "AI 回應格式無效");

        var json = ExtractJson(raw);
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex)
        {
            throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "AI 回應格式無效", ex);
        }
        using (doc)
        {
            return NormalizeRoot(doc.RootElement);
        }
    }

    private static ImageRecognitionResult NormalizeRoot(JsonElement documentRoot)
    {
        var root = UnwrapOpenAi(documentRoot);
        if (root.ValueKind != JsonValueKind.Object)
            throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "AI 回應格式無效");

        var warnings = ReadStrings(root, ["warnings"])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var foodName = ReadString(root, FoodAliases) ?? "未辨識餐點";
        var ingredients = ReadStrings(root, IngredientAliases);
        var nutritionRoot = root.TryGetProperty("nutrition", out var nutrition) && nutrition.ValueKind == JsonValueKind.Object
            ? nutrition : root;
        var values = new NutritionValues
        {
            CaloriesKcal = ReadNumber(nutritionRoot, ["calories_kcal", "calories", "熱量"], "熱量", warnings),
            ProteinG = ReadNumber(nutritionRoot, ["protein_g", "protein", "蛋白質"], "蛋白質", warnings),
            CarbsG = ReadNumber(nutritionRoot, ["carbs_g", "carbs", "碳水", "碳水化合物"], "碳水", warnings),
            FatG = ReadNumber(nutritionRoot, ["fat_g", "fat", "脂肪"], "脂肪", warnings),
            SodiumMg = ReadNumber(nutritionRoot, ["sodium_mg", "sodium", "鈉"], "鈉", warnings, optional: true),
            FiberG = ReadNumber(nutritionRoot, ["fiber_g", "fiber", "纖維", "膳食纖維"], "纖維", warnings, optional: true)
        };
        var weight = ReadNumber(root, ["food_weight_g", "foodWeight", "weight", "重量"], "重量", warnings, optional: true);
        var confidence = ReadNumber(root, ["confidence", "信心", "信賴度"], "信心", warnings, optional: true);
        return new ImageRecognitionResult
        {
            FoodName = foodName,
            Ingredients = ingredients,
            Points = ReadPoints(root, ingredients),
            FoodWeightG = weight,
            Nutrition = values,
            Confidence = confidence,
            Warnings = warnings,
            NeedsManualReview = true
        };
    }

    private static IngredientPoint[] ReadPoints(JsonElement root, IReadOnlyList<string> foods)
    {
        // A hint contains one ingredient offset and one 24x24 grid position.
        // Ignore the entire optional set if labels have shifted or repeat.
        if (foods.Count is < 1 or > 16 ||
            !root.TryGetProperty("points", out var points) || points.ValueKind != JsonValueKind.Array ||
            points.GetArrayLength() < 1 || points.GetArrayLength() > foods.Count ||
            !root.TryGetProperty("ingredients", out var raw) || raw.ValueKind != JsonValueKind.Array ||
            raw.GetArrayLength() != foods.Count || foods.Any(string.IsNullOrWhiteSpace) ||
            foods.Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != foods.Count)
            return [];
        var parsed = new List<IngredientPoint>(points.GetArrayLength());
        foreach (var p in points.EnumerateArray())
        {
            if (p.ValueKind != JsonValueKind.Object || p.EnumerateObject().Take(3).Count() != 2 ||
                !p.TryGetProperty("index", out var i) || i.ValueKind != JsonValueKind.Number ||
                !p.TryGetProperty("cell", out var c) || c.ValueKind != JsonValueKind.Number ||
                !i.TryGetInt32(out var index) || !c.TryGetInt32(out var cell) ||
                index < 0 || index >= foods.Count || cell is < 0 or >= 576 ||
                parsed.Any(q => q.Index == index || q.Cell == cell)) return [];
            parsed.Add(new(index, cell));
        }
        return parsed.ToArray();
    }

    private static string ExtractJson(string raw)
    {
        var text = raw.Trim();
        if (text.StartsWith("```") && text.EndsWith("```"))
        {
            var firstNewline = text.IndexOf('\n');
            text = firstNewline >= 0 ? text[(firstNewline + 1)..^3].Trim() : text[3..^3].Trim();
        }
        return text;
    }

    private static JsonElement UnwrapOpenAi(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            return root;
        var first = choices[0];
        if (!first.TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content))
            return root;
        if (content.ValueKind == JsonValueKind.String)
        {
            var text = content.GetString() ?? "";
            try
            {
                using var doc = JsonDocument.Parse(ExtractJson(text));
                return doc.RootElement.Clone();
            }
            catch (JsonException ex)
            {
                throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "AI 回應格式無效", ex);
            }
        }
        return content;
    }

    private static string? ReadString(JsonElement root, IReadOnlyList<string> aliases)
    {
        foreach (var alias in aliases)
            if (root.TryGetProperty(alias, out var value) && value.ValueKind == JsonValueKind.String)
                return value.GetString();
        return null;
    }

    private static IReadOnlyList<string> ReadStrings(JsonElement root, IReadOnlyList<string> aliases)
    {
        foreach (var alias in aliases)
        {
            if (!root.TryGetProperty(alias, out var value)) continue;
            if (value.ValueKind == JsonValueKind.Array)
                return value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToArray();
            if (value.ValueKind == JsonValueKind.String)
                return [value.GetString()!];
        }
        return [];
    }

    private static decimal? ReadNumber(JsonElement root, IReadOnlyList<string> aliases, string label,
        List<string> warnings, bool optional = false)
    {
        JsonElement value = default;
        var found = aliases.Any(alias => root.TryGetProperty(alias, out value));
        if (!found || value.ValueKind == JsonValueKind.Null || value.ValueKind == JsonValueKind.Undefined)
            return null;
        decimal parsed;
        if (value.ValueKind == JsonValueKind.Number)
        {
            if (!value.TryGetDecimal(out parsed)) throw InvalidNumber(label);
        }
        else if (value.ValueKind == JsonValueKind.String)
        {
            var raw = value.GetString()?.Trim() ?? "";
            if (raw.Contains("nan", StringComparison.OrdinalIgnoreCase) || raw.Contains("infinity", StringComparison.OrdinalIgnoreCase))
                throw InvalidNumber(label);
            var rangeSafeRaw = Regex.Replace(raw, @"(?<=\d)\s*-\s*(?=\d)", " ");
            var matches = NumberRegex.Matches(rangeSafeRaw);
            if (matches.Count == 0 || !decimal.TryParse(matches[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                throw InvalidNumber(label);
            if (matches.Count > 1)
            {
                if (!decimal.TryParse(matches[^1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var last))
                    throw InvalidNumber(label);
                parsed = (parsed + last) / 2m;
                warnings.Add($"{label} 為區間，已取中點");
            }
        }
        else throw InvalidNumber(label);
        if (parsed < 0) throw InvalidNumber(label);
        if (label == "信心" && parsed > 1) throw InvalidNumber(label);
        return parsed;
    }

    private static ImageRecognitionException InvalidNumber(string label) =>
        new(ImageRecognitionFailure.InvalidResponse, $"{label} 數值格式無效");
}
