namespace API_HSN.Services;

public static class HealthyRecipeQueuePolicy
{
    private static readonly IReadOnlySet<string> MealTypes = new HashSet<string>
        { "早餐", "午餐", "晚餐", "點心", "宵夜" };
    private static readonly IReadOnlySet<string> Sources = new HashSet<string>
        { "self_cook", "eat_out", "convenience_store" };

    public static bool ValidRoute(string? mealType, string? source) =>
        mealType is not null && source is not null && MealTypes.Contains(mealType) && Sources.Contains(source);

    public static IReadOnlyList<string> SanitizeLabels(IEnumerable<string>? values) =>
        (values ?? []).Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()[..Math.Min(value.Trim().Length, 100)])
            .Distinct(StringComparer.Ordinal)
            .Take(20)
            .ToArray();
}

public static class UsageReportPolicy
{
    public static readonly IReadOnlySet<string> JobStatuses = new HashSet<string>
        { "queued", "running", "succeeded", "failed", "cancelled" };
    public static readonly IReadOnlySet<string> JobTypes = new HashSet<string>
        { "contract_fake", "photo_recognition", "daily_analysis", "meal_analysis",
          "nutrition_label_recognition", "healthy_recipe_recommendation" };

    public static bool IncludeJobAggregate(string? jobType, string? status) =>
        jobType is not null && status is not null && JobTypes.Contains(jobType) && JobStatuses.Contains(status);

    public static bool ShowAdminNavigation(IEnumerable<string>? roles) =>
        roles?.Any(role => string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase)) == true;
}
