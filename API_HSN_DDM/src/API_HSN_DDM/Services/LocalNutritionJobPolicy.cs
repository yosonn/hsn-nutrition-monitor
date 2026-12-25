using API_HSN_DDM.Contracts;
using API_HSN_DDM.Dtos.Hsn;
using System.Text.Json;

namespace API_HSN_DDM.Services;

public sealed record LocalJobFailure(bool Retryable, string Code, string Message);

public sealed class LocalNutritionJobInputException : Exception { }

public static class LocalNutritionJobPolicy
{
    public static readonly string[] SupportedJobTypes =
        ["meal_analysis", "daily_analysis", "healthy_recipe_recommendation", "nutrition_label_recognition"];

    public static bool ValidWorkerConfiguration(bool fakeEnabled, bool localEnabled) =>
        !(fakeEnabled && localEnabled);

    public static string SerializeForJob(NutritionWorkflowRequest request) => JsonSerializer.Serialize(new
    {
        food_conflicts = request.FoodConflicts,
        workflow_route = request.WorkflowRoute,
        user_disease = request.UserDisease,
        analysis_scope = request.AnalysisScope,
        meal_count = request.MealCount,
        meal_records = request.MealRecords,
        meal_type = request.MealType,
        vlm_analysis = request.VlmAnalysis,
        food_weight = request.FoodWeight,
        output_type = request.OutputType,
        meal_source = request.MealSource,
        leftover_weight = request.LeftoverWeight,
        target_tee_kcal = request.TargetTeeKcal,
        target_protein_g = request.TargetProteinG,
        target_carbs_g = request.TargetCarbsG,
        target_fat_g = request.TargetFatG,
        target_sodium_mg = request.TargetSodiumMg,
        target_fiber_g = request.TargetFiberG,
        height = request.Height,
        weight = request.Weight,
        age = request.Age,
        context_json = request.ContextJson,
        allergen = request.Allergen,
        not_Eating = request.NotEating
    });

    public static NutritionWorkflowRequest MapJob(string jobType, string inputJson, bool localMode = false)
    {
        if (string.IsNullOrWhiteSpace(inputJson) || inputJson.Length > 256 * 1024)
            throw new LocalNutritionJobInputException();
        try
        {
            var request = jobType switch
            {
                "meal_analysis" => JsonSerializer.Deserialize<NutritionWorkflowRequest>(inputJson),
                "daily_analysis" => JsonSerializer.Deserialize<NutritionWorkflowRequest>(inputJson),
                "healthy_recipe_recommendation" => MapHealthy(
                    JsonSerializer.Deserialize<HealthyRecipeQueueRequestDto>(inputJson)),
                _ => null
            };
            if (request is null || !Valid(jobType, request, localMode)) throw new LocalNutritionJobInputException();
            return request;
        }
        catch (JsonException)
        {
            throw new LocalNutritionJobInputException();
        }
    }

    public static LocalJobFailure Classify(DifyWorkflowFailure failure) => failure switch
    {
        DifyWorkflowFailure.Timeout => new(true, "workflow_timeout", "workflow timeout"),
        DifyWorkflowFailure.Unavailable => new(true, "workflow_unavailable", "workflow unavailable"),
        DifyWorkflowFailure.RateLimited => new(true, "workflow_rate_limited", "workflow rate limited"),
        DifyWorkflowFailure.UpstreamError => new(true, "workflow_upstream", "workflow upstream failure"),
        DifyWorkflowFailure.Authentication => new(false, "workflow_authentication", "workflow authentication failed"),
        DifyWorkflowFailure.InvalidRequest => new(false, "workflow_invalid_request", "workflow request invalid"),
        _ => new(false, "workflow_invalid_response", "workflow response invalid")
    };

    public static LocalJobFailure? ValidateResult(NutritionWorkflowResult result)
    {
        if (result.ValidationErrors.Any(value => !string.IsNullOrWhiteSpace(value)))
            return new(false, "workflow_validation_failed", "workflow validation failed");
        if (string.IsNullOrWhiteSpace(result.ReportText))
            return new(false, "workflow_empty_report", "workflow report empty");
        return null;
    }

    public static bool MatchesNetIntake(string mealRecords, JsonElement? totals)
    {
        if (totals is not { ValueKind: JsonValueKind.Object } values) return false;
        using var document = JsonDocument.Parse(mealRecords);
        if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() == 0)
            return false;
        foreach (var key in new[] { "calories_kcal", "protein_g", "carbs_g", "fat_g", "sodium_mg", "fiber_g" })
        {
            var complete = true;
            decimal total = 0;
            foreach (var row in document.RootElement.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("vlm_analysis", out var vlm)
                    || vlm.ValueKind != JsonValueKind.Object || !vlm.TryGetProperty("hsn_nutrition", out var nutrition)
                    || nutrition.ValueKind != JsonValueKind.Object || !nutrition.TryGetProperty("net", out var net)
                    || net.ValueKind != JsonValueKind.Object || !net.TryGetProperty(key, out var amount)) return false;
                if (amount.ValueKind == JsonValueKind.Null) { complete = false; continue; }
                if (amount.ValueKind != JsonValueKind.Number || !amount.TryGetDecimal(out var number) || number < 0)
                    return false;
                if (number > decimal.MaxValue - total) return false;
                total += number;
            }
            if (!values.TryGetProperty(key, out var value)
                && !(key == "carbs_g" && values.TryGetProperty("carbohydrate_g", out value))) return false;
            if (!complete)
            {
                if (value.ValueKind != JsonValueKind.Null) return false;
                continue;
            }
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("min", out var low)
                || !value.TryGetProperty("max", out var high) || low.ValueKind != JsonValueKind.Number
                || high.ValueKind != JsonValueKind.Number || !low.TryGetDecimal(out var lower)
                || !high.TryGetDecimal(out var upper) || lower < 0 || lower != upper || Math.Abs(lower - total) > 0.005m)
                return false;
        }
        return true;
    }

    public static async Task MonitorLeaseAsync(
        Func<CancellationToken, Task<bool>> renew,
        TimeSpan interval,
        CancellationTokenSource processingCancellation,
        Action markLeaseLost)
    {
        while (!processingCancellation.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, processingCancellation.Token);
                if (await renew(processingCancellation.Token)) continue;
            }
            catch (OperationCanceledException) when (processingCancellation.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                // A renewal transport failure means ownership can no longer be proven.
            }
            markLeaseLost();
            processingCancellation.Cancel();
            return;
        }
    }

    private static bool Valid(string jobType, NutritionWorkflowRequest request, bool localMode)
    {
        if (request.WorkflowRoute is null
            || request.UserDisease is null
            || request.AnalysisScope is null
            || request.MealRecords is null
            || request.MealType is null
            || request.VlmAnalysis is null
            || request.OutputType is null
            || request.MealSource is null
            || request.FoodImages is null
            || request.LeftoverImages is null
            || request.ContextJson is null
            || request.Allergen is null
            || request.NotEating is null)
            return false;
        var expectedRoute = jobType switch
        {
            "meal_analysis" => "meal_v810",
            "daily_analysis" => "daily_v811",
            "healthy_recipe_recommendation" => "healthy_recipes",
            _ => ""
        };
        var countValid = jobType switch
        {
            "meal_analysis" => request.MealCount == 1,
            "daily_analysis" => request.MealCount >= 1 && (localMode || request.MealCount <= NutritionJobContextPolicy.DifyDailyMealLimit),
            "healthy_recipe_recommendation" => request.MealCount == 0,
            _ => false
        };
        return request.WorkflowRoute == expectedRoute
            && request.FoodImages.Count == 0
            && request.LeftoverImages.Count == 0
            && request.MealRecords.Length <= NutritionJobContextPolicy.MaxMealRecordsLength
            && request.ContextJson.Length <= 16 * 1024
            && countValid;
    }

    private static NutritionWorkflowRequest? MapHealthy(HealthyRecipeQueueRequestDto? value)
    {
        if (value is null
            || value.Diseases is null
            || value.Allergens is null
            || value.Restrictions is null
            || value.Targets is null
            || value.Actuals is null
            || value.MealType is null
            || value.SourcePreference is null)
            return null;
        var context = JsonSerializer.Serialize(new
        {
            meal_type = value.MealType,
            source_preference = value.SourcePreference,
            profile = new { value.Gender, value.Age, value.Height, value.Weight },
            diseases = value.Diseases,
            medications = value.Medications,
            allergens = value.Allergens,
            restrictions = value.Restrictions,
            care_plan_foods = value.CarePlanFoods,
            excluded_foods = value.ExcludedFoodTerms?.SelectMany(terms => terms)
                .Where(term => !term.StartsWith('!')).Select(term => term.TrimStart('=')).Distinct().Take(120),
            targets = value.Targets,
            actuals = value.Actuals
        });
        return new NutritionWorkflowRequest
        {
            ExcludedFoodTerms = value.ExcludedFoodTerms ?? [],
            RecipeNoticeRules = value.RecipeNoticeRules ?? [],
            RecipeRequestedFoods = value.CarePlanFoods ?? [],
            WorkflowRoute = "healthy_recipes",
            AnalysisScope = "recipe",
            MealType = value.MealType,
            MealSource = value.SourcePreference,
            UserDisease = string.Join("、", value.Diseases),
            Allergen = string.Join("、", value.Allergens),
            NotEating = string.Join("、", value.Restrictions),
            Height = value.Height,
            Weight = value.Weight,
            Age = value.Age,
            ContextJson = context,
            TargetTeeKcal = value.Targets.Calories,
            TargetProteinG = value.Targets.Protein,
            TargetCarbsG = value.Targets.Carbs,
            TargetFatG = value.Targets.Fat,
            TargetSodiumMg = value.Targets.Sodium,
            TargetFiberG = value.Targets.Fiber,
            MealCount = 0
        };
    }
}
