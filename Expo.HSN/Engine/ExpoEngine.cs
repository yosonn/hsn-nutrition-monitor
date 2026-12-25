using API_HSN_DDM.Configs;
using API_HSN_DDM.Contracts;
using API_HSN_DDM.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Text.Json.Serialization;
using WEB_HSN.Services.Hsn;

namespace Expo.HSN.Engine;

public sealed record ExpoScenario(string Id, ExpoAlert[] Alerts);
public sealed record ExpoResult(string Name, string[] Ingredients, decimal? WeightG,
    ExpoNutrients Nutrients, ExpoAlert[] Alerts, string Summary)
{
    // Only the local, one-time pickup endpoint may release this snapshot. Never
    // trust values supplied back by the phone or transfer its simulated profile.
    [JsonIgnore] public object Original { get; init; } = null!;
    public string? Detail { get; init; }
    public ExpoBasis? Basis { get; init; }
    public bool IsAdjusted { get; init; }
    [JsonIgnore] internal string? SourceName { get; init; }
    [JsonIgnore] internal string? SourceIngredients { get; init; }
    public ExpoScenario[] Scenarios => ExpoSafety.Examples(SourceName ?? Name,
        SourceIngredients ?? string.Join("、", Ingredients));
    public IngredientPoint[] Points { get; init; } = [];
    public string[] Portions => ExpoReport.Portions(this);
    public ExpoNutrients[] PerFood => ExpoReport.PerFood(this,Nutrients);
    [JsonIgnore] internal global::HSN.FoodSafety.FoodConflict[]? ReportConflicts { get; init; }
}
public sealed record ExpoBasis(string Method, string[] Sources)
{
    internal static ExpoBasis? From(MealEstimate? estimate)
    {
        if (estimate?.Source is not { } source) return null;
        if (source == "本機 Qwen3-VL" || source == MealNutritionEstimator.EstimateLabel)
            return new("由本機模型估算每 100 公克的營養，再按整份重量換算。", []);
        if (estimate.References.Length != 0)
            return new("把整份重量按餐點與食材分配，再依每 100 公克成分加總。",
                estimate.References.Select(TaiwanFoodDisplay.Text).ToArray());
        return new("以相近食品的參考成分，按整份重量換算。", [TaiwanFoodDisplay.Text(source)]);
    }
}
public sealed record ExpoNutrients(decimal? Kcal, decimal? Protein, decimal? Carbs, decimal? Fat,
    decimal? Sodium, decimal? Fiber);
public sealed record ExpoAlert(string Title, string Text)
{
    public string? Source { get; init; }
    public string? SourceUrl { get; init; }
    public int Level { get; init; }
}

/// <summary>Stateless visitor preview. No account, storage, SQL, diary jobs or Dify invocation.</summary>
public static class ExpoEngine
{
    private static readonly Uri FoodnetUri = new("http://127.0.0.1:18010/");
    private static readonly MealNutritionEstimator Estimator = new(new LocalEstimateClients(),
        NullLogger<MealNutritionEstimator>.Instance);

    public static async Task<ExpoResult> AnalyzeAsync(HttpClient foodnet, byte[] image, string profile, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!ExpoSafety.Valid(profile))
            throw new ArgumentOutOfRangeException(nameof(profile));
        if (foodnet.BaseAddress != FoodnetUri)
            throw new ImageRecognitionException(ImageRecognitionFailure.Unavailable, "展示服務須使用本機辨識。");
        if (!ImageInputValidator.TryDetectContentType(image, out var type))
            throw new ImageRecognitionException(ImageRecognitionFailure.UnreadableImage, "圖片無法讀取。");

        var provider = new QwenVlmImageRecognitionProvider(foodnet, Options.Create(new QwenVlmOptions
        {
            BaseUrl = FoodnetUri.AbsoluteUri, ApiKeyHeader = "x-api-key", TimeoutSeconds = 75
        }));
        ImageRecognitionResult result;
        var filename = type switch { "image/png" => "meal.png", "image/webp" => "meal.webp", _ => "meal.jpg" };
        try { result = await provider.RecognizeAsync(new ImageInput { Bytes = image, ContentType = type, FileName = filename }, ct); }
        catch (Exception ex) when (ex is InvalidOperationException or OverflowException)
        {
            throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "辨識資料格式不正確。", ex);
        }
        var name = result.FoodName.Trim();
        if (name is "" or "未辨識餐點" or "未知" or "無法辨識" or "非食物" or "無食物" or "非餐點" or "無"
            || !result.Ingredients.Any(x => !string.IsNullOrWhiteSpace(x)))
            throw new ImageRecognitionException(ImageRecognitionFailure.NoFood, "照片中找不到可辨識的食物。");
        if (name.Length > 160 || result.Ingredients.Count > 80 || result.Ingredients.Any(x => x.Length > 160) ||
            result.FoodWeightG is < 0 or > 3000)
            throw new ImageRecognitionException(ImageRecognitionFailure.InvalidResponse, "食材或重量無法判讀。");

        // Keep original keys for safety matching and nutrition. Convert for display only.
        var ingredients = string.Join("、", result.Ingredients);
        var conflicts = ExpoSafety.Conflicts(profile, name, ingredients);
        var alerts = ExpoSafety.Alerts(conflicts);
        var estimate = result.FoodWeightG is > 0
            ? await Estimator.EstimateAsync(name, ingredients, result.FoodWeightG, ct, isPhotoPrediction: true) : null;
        var weight = estimate?.Weight ?? result.FoodWeightG;
        ct.ThrowIfCancellationRequested();
        var values = estimate is null ? result.Nutrition :
            MealNutritionEstimator.Merge(estimate.Values, result.Nutrition,
                includeSodium: estimate.Note != MealNutritionEstimator.UncertainAnchovySodiumNote);
        var nutrients = new ExpoNutrients(values.CaloriesKcal, values.ProteinG, values.CarbsG, values.FatG,
            values.SodiumMg, values.FiberG);
        var display = TaiwanFoodDisplay.Text(name);
        var labels = result.Ingredients.Select(x => TaiwanFoodDisplay.Text(x.Trim())).Where(x => x.Length > 0)
            .Distinct(StringComparer.Ordinal).ToArray();
        // Match PhotoEndPoints.ToResponse. Keep the original terms for the authenticated
        // user's safety check, manual edits, and SaveMeal's unchanged-food comparison.
        static string? Num(decimal? v) => v?.ToString("0.##", CultureInfo.InvariantCulture);
        return new(display, labels, weight, nutrients, alerts,
            Summary(display, weight, nutrients, profile, alerts, estimate?.Note, result.Warnings))
        {
            SourceName = name, SourceIngredients = ingredients, ReportConflicts = conflicts,
            Points = labels.Length == result.Ingredients.Count &&
                     labels.Distinct(StringComparer.OrdinalIgnoreCase).Count() == labels.Length
                     ? result.Points.ToArray() : [],
            Basis = ExpoBasis.From(estimate),
            Original = new
            {
                result.FoodName, result.Confidence, result.Warnings, result.NeedsManualReview,
                Analysis = new
                {
                    result.FoodName, result.Ingredients, FoodWeight = weight,
                    NutritionReference = estimate?.Source ?? (MealNutritionEstimator.HasAny(values) ? MealNutritionEstimator.EstimateLabel : null),
                    Nutrition = new
                    {
                        Calories = Num(nutrients.Kcal), Protein = Num(nutrients.Protein), Carbs = Num(nutrients.Carbs),
                        Fat = Num(nutrients.Fat), Sodium = Num(nutrients.Sodium), Fiber = Num(nutrients.Fiber),
                        Note = estimate?.Note
                    }
                }
            }
        };
    }

    private static string Summary(string name, decimal? grams, ExpoNutrients n, string profile, ExpoAlert[] alerts,
        string? estimateNote, IReadOnlyList<string> warnings)
    {
        var meal = (grams, n.Kcal) switch
        {
            (decimal g, decimal kcal) => $"這份{name}約 {g:0.#} 公克，熱量約 {kcal:0.#} 大卡。",
            (decimal g, null) => $"這份{name}約 {g:0.#} 公克，暫時無法估算熱量。",
            _ => $"辨識到{name}，無法從照片判斷完整份量。"
        };
        // A partial estimate must be identified as such. Do not expose raw model prose.
        if (estimateNote is not null) return meal + estimateNote;
        if (warnings.Any(x => x.Contains("主食受遮蔽", StringComparison.Ordinal)))
            return meal + "部分主食受到遮擋，估值可能不完整。";
        if (warnings.Any(x => x.Contains("種類待確認", StringComparison.Ordinal)))
            return meal + "照片中的肉品種類尚未確定。";
        if (name == "飲品（種類未明）") return "看得出是飲品，請讓包裝上的品名清楚入鏡。";
        if (alerts.Length > 0) return meal;
        return meal + (profile switch
        {
            "egg" => "照片無法排除醬料或內餡含蛋。",
            "vegetarian" => "照片難以判斷湯底或烹調用油的來源。",
            _ when n.Protein is decimal protein && n.Fiber is decimal fiber =>
                $"估計含蛋白質 {protein:0.#} 公克、膳食纖維 {fiber:0.#} 公克。",
            _ => ""
        });
    }

    // Only used for dishes absent from the reference tables. Share a bounded connection
    // pool, but never pass the Foodnet key or image bytes to the nutrient estimator.
    private sealed class LocalEstimateClients : IHttpClientFactory
    {
        private readonly SocketsHttpHandler handler = new()
        {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        public HttpClient CreateClient(string name) => name == "LocalOllama"
            ? new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://127.0.0.1:11435/") }
            : throw new ArgumentException(nameof(name));
    }
}
