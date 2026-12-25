using API_HSN_DDM.Dtos.Hsn;

namespace API_HSN_DDM.Services;

public static class HealthyRecipeContextPolicy
{
    public static HealthyRecipeQueueRequestDto Build(
        HealthyRecipeQueueOptionsDto options,
        UserProfileDto? profile,
        NutritionTargetDto? targets,
        IEnumerable<UserDiseaseResponseDto>? diseases,
        IEnumerable<UserDietRestrictionDto>? restrictions,
        IEnumerable<DietLogDetailDto>? meals,
        DateTime today)
    {
        var restrictionList = restrictions?.ToArray() ?? [];
        return new HealthyRecipeQueueRequestDto
        {
            MealType = options.MealType,
            SourcePreference = options.SourcePreference,
            CarePlanFoods = Labels(options.CarePlanFoods),
            Gender = profile?.Gender,
            Age = Age(profile?.Birthday, today.Date),
            Height = profile?.Height,
            Weight = profile?.Weight,
            Diseases = Labels(diseases?.Select(value => value.CatName)),
            Allergens = Labels(restrictionList.Where(value => value.RestrictionType == "過敏原")
                .Select(value => value.RestrictionName)),
            Restrictions = Labels(restrictionList.Where(value => value.RestrictionType == "飲食禁忌")
                .Select(value => value.RestrictionName)),
            Targets = new HealthyRecipeNutritionDto
            {
                Calories = targets?.Calories, Protein = targets?.Protein, Carbs = targets?.Carbs,
                Fat = targets?.Fat, Sodium = targets?.Sodium, Fiber = targets?.Fiber
            },
            Actuals = new HealthyRecipeNutritionDto
            {
                Calories = NetSum(meals, value => value.TotalCalories, value => value.DeductedCalories),
                Protein = NetSum(meals, value => value.Protein, value => value.DeductedProtein),
                Carbs = NetSum(meals, value => value.Carbs, value => value.DeductedCarbs),
                Fat = NetSum(meals, value => value.Fat, value => value.DeductedFat),
                Sodium = NetSum(meals, value => value.Sodium, value => value.DeductedSodium),
                Fiber = NetSum(meals, value => value.Fiber, value => value.DeductedFiber)
            }
        };
    }

    private static decimal? NetSum(
        IEnumerable<DietLogDetailDto>? meals,
        Func<DietLogDetailDto, decimal?> value,
        Func<DietLogDetailDto, decimal?> deduction)
    {
        var known = (meals ?? []).Select(meal =>
        {
            var actual = value(meal);
            var deducted = deduction(meal);
            var hasLeftover = meal.IsLeftover == true || meal.LeftoverWeight.HasValue;
            return actual.HasValue && (!hasLeftover || deducted.HasValue) ? Math.Max(0, actual.Value - (deducted ?? 0)) : (decimal?)null;
        }).Where(item => item.HasValue).Select(item => item!.Value).ToArray();
        return known.Length == 0 ? null : known.Sum();
    }

    private static IReadOnlyList<string> Labels(IEnumerable<string?>? values) =>
        (values ?? []).Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim()[..Math.Min(value.Trim().Length, 100)])
            .Distinct(StringComparer.Ordinal).Take(20).ToArray();

    private static int? Age(DateTime? birthday, DateTime today)
    {
        if (!birthday.HasValue || birthday.Value.Date > today) return null;
        var age = today.Year - birthday.Value.Year;
        if (birthday.Value.Date > today.AddYears(-age)) age--;
        return age is >= 0 and <= 130 ? age : null;
    }
}
