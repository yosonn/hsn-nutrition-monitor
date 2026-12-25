namespace API_HSN.Services;

public sealed record NutritionValues(
    decimal? Calories,
    decimal? Protein,
    decimal? Carbs,
    decimal? Fat,
    decimal? Sodium,
    decimal? Fiber);

public sealed record NutritionAlertCandidate(
    string NutrientCode,
    string Direction,
    decimal Target,
    decimal Actual,
    string ReasonCode);

public static class NutritionAlertPolicy
{
    public static IReadOnlyList<NutritionAlertCandidate> Evaluate(
        NutritionValues targets,
        NutritionValues actuals,
        bool dayComplete)
    {
        var alerts = new List<NutritionAlertCandidate>();
        AddMaximum(alerts, "calories", targets.Calories, actuals.Calories);
        AddMinimum(alerts, "protein", targets.Protein, actuals.Protein, dayComplete);
        AddMaximum(alerts, "carbs", targets.Carbs, actuals.Carbs);
        AddMaximum(alerts, "fat", targets.Fat, actuals.Fat);
        AddMaximum(alerts, "sodium", targets.Sodium, actuals.Sodium);
        AddMinimum(alerts, "fiber", targets.Fiber, actuals.Fiber, dayComplete);
        return alerts;
    }

    private static void AddMaximum(List<NutritionAlertCandidate> alerts, string code, decimal? target, decimal? actual)
    {
        if (target.HasValue && actual.HasValue && actual.Value > target.Value)
            alerts.Add(new(code, "max", target.Value, actual.Value, "target_max_exceeded"));
    }

    private static void AddMinimum(List<NutritionAlertCandidate> alerts, string code, decimal? target, decimal? actual, bool dayComplete)
    {
        if (dayComplete && target.HasValue && actual.HasValue && actual.Value < target.Value)
            alerts.Add(new(code, "min", target.Value, actual.Value, "target_min_not_met"));
    }
}

public sealed record NutritionTrendPoint(DateOnly Date, decimal? Value);

public static class NutritionTrendPolicy
{
    public static IReadOnlyList<NutritionTrendPoint> ObservedPoints(IEnumerable<NutritionTrendPoint> points) =>
        points.Where(point => point.Value.HasValue).OrderBy(point => point.Date).ToArray();
}

public static class ExperienceModePolicy
{
    public const string Standard = "standard";
    public const string SeniorFriendly = "senior_friendly";

    public static bool IsAllowed(string? value) => value is Standard or SeniorFriendly;
}
