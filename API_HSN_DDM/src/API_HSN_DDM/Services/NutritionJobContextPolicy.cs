using API_HSN_DDM.Contracts;
using API_HSN_DDM.Dtos.Hsn;
using System.Text.Json;

namespace API_HSN_DDM.Services;

public sealed class NutritionJobContextValidationException : Exception { }

public static class NutritionJobContextPolicy
{
    internal const int DifyDailyMealLimit = 10;
    internal const int MaxMealRecordsLength = 64 * 1024;

    public static NutritionWorkflowRequest Create(
        string jobType,
        DateTime date,
        UserProfileDto? profile,
        NutritionTargetDto? targets,
        IEnumerable<UserDiseaseResponseDto>? diseases,
        IEnumerable<UserDietRestrictionDto>? restrictions,
        IReadOnlyList<DietLogDetailDto> meals,
        bool localMode = false, IEnumerable<string>? selectedMedications = null)
    {
        if (jobType is not ("meal_analysis" or "daily_analysis")
            || meals.Count < 1
            || (!localMode && meals.Count > DifyDailyMealLimit)
            || (jobType == "meal_analysis" && meals.Count != 1))
            throw new NutritionJobContextValidationException();
        var analysisScope = jobType == "daily_analysis" ? "daily" : "meal";
        var diseaseNames = Labels(diseases?.Select(value => value.CatName));
        var restrictionList = restrictions?.ToArray() ?? [];
        var allergens = Labels(restrictionList.Where(value => value.RestrictionType == "過敏原")
            .Select(value => value.RestrictionName));
        var taboos = Labels(restrictionList.Where(value => value.RestrictionType == "飲食禁忌")
            .Select(value => value.RestrictionName));
        var age = Age(profile?.Birthday, date.Date);
        var hsnContext = new
        {
            analysis_scope = analysisScope,
            nutrition_scope = "net",
            profile = new { gender = profile?.Gender, age, height = profile?.Height, weight = profile?.Weight },
            diseases = diseaseNames,
            medications = (selectedMedications ?? []).Concat(Labels(profile?.Medications?.Split(['、', '，', ',', '\r', '\n'])))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            allergens,
            restrictions = taboos
        };
        var records = meals.Select(value =>
        {
            var original = new
            {
                calories_kcal = value.TotalCalories,
                protein_g = value.Protein,
                carbs_g = value.Carbs,
                fat_g = value.Fat,
                sodium_mg = value.Sodium,
                fiber_g = value.Fiber
            };
            var hasLeftover = value.IsLeftover == true || value.LeftoverWeight.HasValue;
            var net = new
            {
                calories_kcal = Net(value.TotalCalories, value.DeductedCalories, hasLeftover),
                protein_g = Net(value.Protein, value.DeductedProtein, hasLeftover),
                carbs_g = Net(value.Carbs, value.DeductedCarbs, hasLeftover),
                fat_g = Net(value.Fat, value.DeductedFat, hasLeftover),
                sodium_mg = Net(value.Sodium, value.DeductedSodium, hasLeftover),
                fiber_g = Net(value.Fiber, value.DeductedFiber, hasLeftover)
            };
            var vlm = new
            {
                schema_version = "1.0",
                food_name = Label(value.MealName) ?? "已記錄餐點",
                ingredients = Labels(value.Ingredients?.Split(['、', '，', ',', '\r', '\n'])),
                food_weight_g = value.FoodWeight,
                nutrition = net,
                estimated_nutrients = value.EstimatedNutrients,
                hsn_nutrition = new { original, net },
                hsn_context = localMode ? null : hsnContext
            };
            return new
            {
                // C# matches conflicts to the original row even when two dishes have the
                // same name. The Dify mapper removes this field from the transmitted copy.
                log_id = value.LogId,
                meal_type = value.MealType,
                record_date = value.RecordDate?.ToString("yyyy-MM-dd"),
                food_weight = value.FoodWeight,
                leftover_weight = value.LeftoverWeight,
                has_leftover = hasLeftover,
                vlm_analysis = vlm
            };
        }).ToArray();
        var profileContext = JsonSerializer.Serialize(hsnContext);
        var meal = meals.Count == 1 ? meals[0] : null;
        var mealRecords = JsonSerializer.Serialize(records);
        if (mealRecords.Length > MaxMealRecordsLength)
            throw new NutritionJobContextValidationException();
        return new NutritionWorkflowRequest
        {
            WorkflowRoute = jobType == "daily_analysis" ? "daily_v811" : "meal_v810",
            AnalysisScope = analysisScope,
            MealCount = meals.Count,
            MealRecords = mealRecords,
            MealType = meal?.MealType ?? "",
            VlmAnalysis = meal is null ? "" : JsonSerializer.Serialize(records[0].vlm_analysis),
            FoodWeight = meal?.FoodWeight,
            LeftoverWeight = meal?.LeftoverWeight,
            OutputType = "text",
            UserDisease = string.Join("、", diseaseNames),
            Allergen = string.Join("、", allergens),
            NotEating = string.Join("、", taboos),
            Height = profile?.Height,
            Weight = profile?.Weight,
            Age = age,
            ContextJson = profileContext,
            TargetTeeKcal = targets?.Calories,
            TargetProteinG = targets?.Protein,
            TargetCarbsG = targets?.Carbs,
            TargetFatG = targets?.Fat,
            TargetSodiumMg = targets?.Sodium,
            TargetFiberG = targets?.Fiber
        };
    }

    private static decimal? Net(decimal? value, decimal? deducted, bool hasLeftover) =>
        value.HasValue && (!hasLeftover || deducted.HasValue) ? Math.Max(0, value.Value - (deducted ?? 0)) : null;

    private static string? Label(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed[..Math.Min(trimmed.Length, 100)];
    }

    private static IReadOnlyList<string> Labels(IEnumerable<string?>? values) =>
        (values ?? []).Select(Label).OfType<string>()
            .Distinct(StringComparer.Ordinal).Take(20).ToArray();

    private static int? Age(DateTime? birthday, DateTime today)
    {
        if (!birthday.HasValue || birthday.Value.Date > today) return null;
        var age = today.Year - birthday.Value.Year;
        if (birthday.Value.Date > today.AddYears(-age)) age--;
        return age is >= 0 and <= 130 ? age : null;
    }
}
