using API_HSN_DDM.Contracts;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace API_HSN_DDM.Services;

public static class DifyWorkflowMapper
{
    public static Dictionary<string, object?> ToInputs(
        NutritionWorkflowRequest request,
        IReadOnlyList<string>? foodFileIds = null,
        IReadOnlyList<string>? leftoverFileIds = null)
    {
        static object[] Images(IReadOnlyList<string> ids) => ids.Select(id => new
        {
            type = "image",
            transfer_method = "local_file",
            upload_file_id = id
        }).Cast<object>().ToArray();

        var foodIds = foodFileIds ?? [];
        var leftoverIds = leftoverFileIds ?? [];
        if (foodIds.Count != request.FoodImages.Count || leftoverIds.Count != request.LeftoverImages.Count)
            throw new ArgumentException("Dify file upload IDs must match image inputs.");

        return request.WorkflowRoute.ToLowerInvariant() switch
        {
            "meal_v810" or "daily_v811" => MealInputs(request, Images(foodIds), Images(leftoverIds)),
            "leftover_v2" => LeftoverInputs(request, Images(foodIds), Images(leftoverIds)),
            "healthy_recipes" => HealthyRecipeInputs(request),
            _ => throw new ArgumentException("Dify workflow route is not allowed.")
        };
    }

    private static Dictionary<string, object?> MealInputs(
        NutritionWorkflowRequest request,
        object[] foodImages,
        object[] leftoverImages) => new()
    {
        ["user_disease"] = request.UserDisease,
        ["report_mode"] = "hsn_snapshot",
        ["verified_sources"] = System.Text.Json.JsonSerializer.Serialize(DifyReportEvidence.RequestedSources(request)),
        ["verified_topics"] = string.Join("、", (request.FoodConflicts ?? []).Where(c => c.Kind == "medication")
            .Select(c => c.Food + "和" + c.Subject + "的食藥交互作用").Distinct().Take(8)),
        ["analysis_scope"] = request.AnalysisScope,
        ["meal_count"] = request.MealCount,
        ["meal_records"] = WithoutLogIdentifiers(request.MealRecords),
        ["meal_type"] = request.MealType,
        ["vlm_analysis"] = request.VlmAnalysis,
        ["food_weight"] = request.FoodWeight,
        ["output_type"] = request.OutputType,
        ["meal_source"] = request.MealSource,
        ["leftover_weight"] = request.LeftoverWeight,
        ["food_images"] = foodImages,
        ["leftover_images"] = leftoverImages,
        ["target_tee_kcal"] = request.TargetTeeKcal,
        ["target_protein_g"] = request.TargetProteinG,
        ["target_carbs_g"] = request.TargetCarbsG,
        ["target_fat_g"] = request.TargetFatG,
        ["target_sodium_mg"] = request.TargetSodiumMg,
        ["target_fiber_g"] = request.TargetFiberG
    };

    private static Dictionary<string, object?> LeftoverInputs(
        NutritionWorkflowRequest request,
        object[] beforeImages,
        object[] afterImages) => new()
    {
        ["meal_count"] = request.MealCount,
        ["meal_records"] = WithoutLogIdentifiers(request.MealRecords),
        ["before_images"] = beforeImages,
        ["after_images"] = afterImages
    };

    // Local jobs can still be queued when the operator switches modes. Keep identifiers
    // for the local safety checks, but strip them from the workflow copy at the boundary.
    private static string WithoutLogIdentifiers(string records)
    {
        try
        {
            if (JsonNode.Parse(records) is not JsonArray rows) throw new JsonException();
            foreach (var item in rows)
            {
                if (item is not JsonObject row) throw new JsonException();
                row.Remove("log_id");
            }
            return rows.ToJsonString();
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new DifyWorkflowException(DifyWorkflowFailure.InvalidRequest, "餐點資料格式無效", ex);
        }
    }

    private static Dictionary<string, object?> HealthyRecipeInputs(NutritionWorkflowRequest request) => new()
    {
        ["eligible_recipes"] = System.Text.Json.JsonSerializer.Serialize(request.EligibleRecipes.Select(card => new
            { title = card.Title, ingredients = card.Ingredients, steps = card.Steps })),
        ["user_disease"] = request.UserDisease,
        ["meal_type"] = request.MealType,
        ["height"] = request.Height,
        ["weight"] = request.Weight,
        ["age"] = request.Age,
        ["context_json"] = request.ContextJson,
        ["allergen"] = request.Allergen,
        ["not_Eating"] = request.NotEating
    };
}
