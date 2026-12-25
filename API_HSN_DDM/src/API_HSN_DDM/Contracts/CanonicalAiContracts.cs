using System.Text.Json;
using System.Text.Json.Serialization;

namespace API_HSN_DDM.Contracts;

/// <summary>外部影像模型的唯一內部契約；provider-specific JSON 不得穿透此層。</summary>
public sealed class ImageInput
{
    [JsonPropertyName("bytes")]
    public byte[] Bytes { get; init; } = [];

    [JsonPropertyName("file_name")]
    public string FileName { get; init; } = "image.jpg";

    [JsonPropertyName("content_type")]
    public string ContentType { get; init; } = "image/jpeg";
}

public sealed class NutritionValues
{
    [JsonPropertyName("calories_kcal")]
    public decimal? CaloriesKcal { get; init; }

    [JsonPropertyName("protein_g")]
    public decimal? ProteinG { get; init; }

    [JsonPropertyName("carbs_g")]
    public decimal? CarbsG { get; init; }

    [JsonPropertyName("fat_g")]
    public decimal? FatG { get; init; }

    [JsonPropertyName("sodium_mg")]
    public decimal? SodiumMg { get; init; }

    [JsonPropertyName("fiber_g")]
    public decimal? FiberG { get; init; }
}

public sealed record IngredientPoint(int Index, int Cell);

public sealed class ImageRecognitionResult
{
    // Input-only hint for the current exhibition photo. Never persist it in
    // the canonical analysis or the desktop hand-off, even if present.
    [JsonIgnore]
    public IReadOnlyList<IngredientPoint> Points { get; init; } = [];

    [JsonPropertyName("schema_version")]
    public string SchemaVersion { get; init; } = "1.0";

    [JsonPropertyName("food_name")]
    public string FoodName { get; init; } = "未辨識餐點";

    [JsonPropertyName("ingredients")]
    public IReadOnlyList<string> Ingredients { get; init; } = [];

    [JsonPropertyName("food_weight_g")]
    public decimal? FoodWeightG { get; init; }

    [JsonPropertyName("nutrition")]
    public NutritionValues Nutrition { get; init; } = new();

    [JsonPropertyName("confidence")]
    public decimal? Confidence { get; init; }

    [JsonPropertyName("warnings")]
    public IReadOnlyList<string> Warnings { get; init; } = [];

    [JsonPropertyName("needs_manual_review")]
    public bool NeedsManualReview { get; init; } = true;
}

/// <summary>既有 /photo/RecognizeFood 外殼；其欄位名稱刻意維持 WEB 相容性。</summary>
public sealed class LegacyPhotoResponse
{
    [JsonPropertyName("status")]
    public int Status { get; init; }

    [JsonPropertyName("description")]
    public string Description { get; init; } = "Success";

    [JsonPropertyName("data")]
    public LegacyPhotoData? Data { get; init; }
}

public sealed class LegacyPhotoData
{
    [JsonPropertyName("foodName")]
    public string? FoodName { get; init; }

    [JsonPropertyName("confidence")]
    public decimal? Confidence { get; init; }

    [JsonPropertyName("warnings")]
    public IReadOnlyList<string> Warnings { get; init; } = [];

    [JsonPropertyName("needsManualReview")]
    public bool NeedsManualReview { get; init; } = true;

    [JsonPropertyName("analysis")]
    public LegacyPhotoAnalysis Analysis { get; init; } = new();
}

public sealed class LegacyPhotoAnalysis
{
    [JsonPropertyName("foodName")]
    public string? FoodName { get; init; }

    [JsonPropertyName("ingredients")]
    public IReadOnlyList<string> Ingredients { get; init; } = [];

    [JsonPropertyName("foodWeight")]
    public decimal? FoodWeight { get; init; }

    [JsonPropertyName("nutrition")]
    public LegacyNutrition Nutrition { get; init; } = new();
}

public sealed class LegacyNutrition
{
    [JsonPropertyName("calories")]
    public string? Calories { get; init; }

    [JsonPropertyName("protein")]
    public string? Protein { get; init; }

    [JsonPropertyName("carbs")]
    public string? Carbs { get; init; }

    [JsonPropertyName("fat")]
    public string? Fat { get; init; }

    [JsonPropertyName("sodium")]
    public string? Sodium { get; init; }

    [JsonPropertyName("fiber")]
    public string? Fiber { get; init; }
}

public sealed class NutritionWorkflowRequest
{
    [JsonIgnore]
    internal IReadOnlyList<RecipeCard> EligibleRecipes { get; set; } = [];
    [JsonPropertyName("food_conflicts")]
    public HSN.FoodSafety.FoodConflict[]? FoodConflicts { get; set; }

    [JsonPropertyName("excluded_food_terms")]
    public IReadOnlyList<string[]> ExcludedFoodTerms { get; init; } = [];
    [JsonIgnore]
    internal IReadOnlyList<HSN.FoodSafety.FoodSafetyRule> RecipeNoticeRules { get; init; } = [];
    [JsonIgnore]
    internal IReadOnlyList<string> RecipeRequestedFoods { get; init; } = [];

    [JsonPropertyName("workflow_route")]
    public string WorkflowRoute { get; init; } = "meal_v810";

    [JsonPropertyName("user_disease")]
    public string UserDisease { get; init; } = "";

    [JsonPropertyName("analysis_scope")]
    public string AnalysisScope { get; init; } = "daily";

    [JsonPropertyName("meal_count")]
    public int MealCount { get; init; } = 1;

    [JsonPropertyName("meal_records")]
    public string MealRecords { get; init; } = "";

    [JsonPropertyName("meal_type")]
    public string MealType { get; init; } = "";

    [JsonPropertyName("vlm_analysis")]
    public string VlmAnalysis { get; init; } = "";

    [JsonPropertyName("food_weight")]
    public decimal? FoodWeight { get; init; }

    [JsonPropertyName("output_type")]
    public string OutputType { get; init; } = "text";

    [JsonPropertyName("meal_source")]
    public string MealSource { get; init; } = "";

    [JsonPropertyName("leftover_weight")]
    public decimal? LeftoverWeight { get; init; }

    [JsonPropertyName("food_images")]
    public IReadOnlyList<ImageInput> FoodImages { get; init; } = [];

    [JsonPropertyName("leftover_images")]
    public IReadOnlyList<ImageInput> LeftoverImages { get; init; } = [];

    [JsonPropertyName("target_tee_kcal")]
    public decimal? TargetTeeKcal { get; init; }

    [JsonPropertyName("target_protein_g")]
    public decimal? TargetProteinG { get; init; }

    [JsonPropertyName("target_carbs_g")]
    public decimal? TargetCarbsG { get; init; }

    [JsonPropertyName("target_fat_g")]
    public decimal? TargetFatG { get; init; }

    [JsonPropertyName("target_sodium_mg")]
    public decimal? TargetSodiumMg { get; init; }

    [JsonPropertyName("target_fiber_g")]
    public decimal? TargetFiberG { get; init; }

    [JsonPropertyName("height")]
    public decimal? Height { get; init; }

    [JsonPropertyName("weight")]
    public decimal? Weight { get; init; }

    [JsonPropertyName("age")]
    public int? Age { get; init; }

    [JsonPropertyName("context_json")]
    public string ContextJson { get; init; } = "";

    [JsonPropertyName("allergen")]
    public string Allergen { get; init; } = "";

    [JsonPropertyName("not_Eating")]
    public string NotEating { get; init; } = "";
}

public sealed record RecipeCard(string Title, IReadOnlyList<string> Ingredients, IReadOnlyList<string> Steps);

public sealed record NutritionWorkflowResult
{
    [JsonPropertyName("analysis_mode")]
    public string? AnalysisMode { get; init; }

    [JsonPropertyName("schema_version")]
    public string SchemaVersion { get; init; } = "1.0";

    [JsonPropertyName("validation_errors")]
    public IReadOnlyList<string> ValidationErrors { get; init; } = [];

    [JsonPropertyName("daily_total")]
    public JsonElement? DailyTotal { get; init; }

    [JsonPropertyName("nutrition_total")]
    public JsonElement? NutritionTotal { get; init; }

    [JsonPropertyName("target_comparison")]
    public JsonElement? TargetComparison { get; init; }

    [JsonPropertyName("meals")]
    public IReadOnlyList<JsonElement> Meals { get; init; } = [];

    [JsonPropertyName("rag_evidence")]
    public IReadOnlyList<JsonElement> RagEvidence { get; init; } = [];

    // Set only by the local verifier, never copied from the workflow response.
    [JsonPropertyName("rag_requested_count")]
    public int? RagRequestedCount { get; init; }

    [JsonPropertyName("report_text")]
    public string? ReportText { get; init; }

    [JsonPropertyName("summary_text")]
    public string? SummaryText { get; init; }
    internal string? NetIntakeSentence { get; init; }

    [JsonPropertyName("recipe_cards")]
    public IReadOnlyList<RecipeCard> RecipeCards { get; init; } = [];

    [JsonIgnore]
    internal IReadOnlyList<string> RecipeOrder { get; init; } = [];

    [JsonPropertyName("recipe_note")]
    public string? RecipeNote { get; init; }
    [JsonPropertyName("recipe_cautions")]
    public IReadOnlyList<HSN.FoodSafety.FoodConflict> RecipeCautions { get; init; } = [];

    [JsonPropertyName("citations")]
    public IReadOnlyList<JsonElement> Citations { get; init; } = [];

    [JsonPropertyName("run_id")]
    public string? RunId { get; init; }
}

public interface IImageRecognitionProvider
{
    Task<ImageRecognitionResult> RecognizeAsync(ImageInput input, CancellationToken cancellationToken = default);
}

public interface INutritionWorkflowClient
{
    Task<NutritionWorkflowResult> RunAsync(
        NutritionWorkflowRequest request,
        CancellationToken cancellationToken = default);
}

public static class CanonicalContractMapper
{
    public static LegacyPhotoResponse ToLegacyPhotoResponse(ImageRecognitionResult result)
    {
        var nutrition = result.Nutrition;
        return new LegacyPhotoResponse
        {
            Status = 1,
            Description = "Success",
            Data = new LegacyPhotoData
            {
                FoodName = result.FoodName,
                Confidence = result.Confidence,
                Warnings = result.Warnings,
                NeedsManualReview = result.NeedsManualReview,
                Analysis = new LegacyPhotoAnalysis
                {
                    FoodName = result.FoodName,
                    Ingredients = result.Ingredients,
                    FoodWeight = result.FoodWeightG,
                    Nutrition = new LegacyNutrition
                    {
                        Calories = Number(nutrition.CaloriesKcal),
                        Protein = Number(nutrition.ProteinG),
                        Carbs = Number(nutrition.CarbsG),
                        Fat = Number(nutrition.FatG),
                        Sodium = Number(nutrition.SodiumMg),
                        Fiber = Number(nutrition.FiberG)
                    }
                }
            }
        };
    }

    private static string? Number(decimal? value) =>
        value?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
