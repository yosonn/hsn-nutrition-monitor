using System.Globalization;

namespace API_HSN.Services;

public sealed record DailyNutritionValues(
    decimal? Calories, decimal? Protein, decimal? Carbs,
    decimal? Fat, decimal? Sodium, decimal? Fiber);

public sealed record DailyNutritionMeal(
    DailyNutritionValues Original,
    DailyNutritionValues Deducted,
    bool HasLeftover,
    string? MealType = null);

public sealed record DailyNutrientSummary(
    string Code,
    decimal? KnownSubtotal,
    int KnownCount,
    int MealCount,
    bool IsComplete,
    decimal? Target,
    decimal? Difference);

public sealed record DailyNutritionSummary(
    DateTime Date,
    int MealCount,
    IReadOnlyDictionary<string, DailyNutrientSummary> Nutrients,
    bool NutritionComplete,
    IReadOnlyList<string> IncompleteNutrients,
    string FullReport,
    string ShortAdvice);

public static class DailyNutritionSummaryPolicy
{
    private static readonly (string Code, string Label, string Unit)[] Fields =
    [
        ("calories", "熱量", "kcal"), ("protein", "蛋白質", "g"),
        ("carbs", "碳水化合物", "g"), ("fat", "脂肪", "g"),
        ("sodium", "鈉", "mg"), ("fiber", "膳食纖維", "g")
    ];

    public static DailyNutritionSummary Summarize(
        DateTime date,
        IReadOnlyList<DailyNutritionMeal> meals,
        DailyNutritionValues? targets)
    {
        var nutrients = new Dictionary<string, DailyNutrientSummary>(StringComparer.Ordinal);
        foreach (var (code, _, _) in Fields)
        {
            var values = meals.Select(meal => Net(Value(meal.Original, code), Value(meal.Deducted, code), meal.HasLeftover))
                .ToArray();
            var known = values.Where(value => value.HasValue).Select(value => value!.Value).ToArray();
            decimal? subtotal = known.Length == 0 ? null : known.Sum();
            decimal? target = targets is null ? null : Value(targets, code);
            var isComplete = meals.Count > 0 && known.Length == meals.Count;
            decimal? difference = isComplete && subtotal.HasValue && target.HasValue
                ? subtotal.Value - target.Value : null;
            nutrients[code] = new DailyNutrientSummary(
                code, subtotal, known.Length, meals.Count,
                isComplete,
                target, difference);
        }
        var incomplete = nutrients.Values.Where(value => !value.IsComplete).Select(value => value.Code).ToArray();
        var full = BuildFullReport(date, meals.Count, nutrients);
        var shortAdvice = meals.Count == 0
            ? "當日尚無飲食記錄；六項營養無法計算。"
            : incomplete.Length == 0
                ? $"當日已記錄 {meals.Count} 餐，六項營養皆有完整淨攝取資料。"
                : $"當日已記錄 {meals.Count} 餐；部分營養僅能顯示已知小計，不代表完整全日攝取。";
        return new DailyNutritionSummary(date.Date, meals.Count, nutrients,
            meals.Count > 0 && incomplete.Length == 0, incomplete, full, shortAdvice);
    }

    public static decimal? Net(decimal? original, decimal? deducted, bool hasLeftover)
    {
        if (!original.HasValue || (hasLeftover && !deducted.HasValue)) return null;
        return Math.Max(0, original.Value - (deducted ?? 0));
    }

    private static string BuildFullReport(
        DateTime date, int mealCount, IReadOnlyDictionary<string, DailyNutrientSummary> nutrients)
    {
        var lines = new List<string>
        {
            $"# {date:yyyy-MM-dd} 當日營養摘要",
            $"已記錄餐數：{mealCount} 餐。"
        };
        foreach (var (code, label, unit) in Fields)
        {
            var item = nutrients[code];
            var amount = item.KnownSubtotal.HasValue
                ? item.IsComplete
                    ? $"淨攝取 {Format(item.KnownSubtotal.Value)} {unit}"
                    : $"已知小計 {Format(item.KnownSubtotal.Value)} {unit}（{item.KnownCount}/{item.MealCount} 餐已知）"
                : "尚無已知數值";
            var target = item.Target.HasValue
                ? $"自訂目標 {Format(item.Target.Value)} {unit}"
                : "自訂目標未設定";
            var difference = item.Difference.HasValue
                ? $"；與自訂目標差 {Signed(item.Difference.Value)} {unit}"
                : item.Target.HasValue && !item.IsComplete ? "；資料不完整，未與目標比較" : "";
            lines.Add($"- {label}：{amount}；{target}{difference}");
        }
        lines.Add("本摘要只陳述已記錄資料與使用者自訂目標，缺值不補 0。");
        return string.Join(Environment.NewLine, lines);
    }

    private static decimal? Value(DailyNutritionValues values, string code) => code switch
    {
        "calories" => values.Calories, "protein" => values.Protein, "carbs" => values.Carbs,
        "fat" => values.Fat, "sodium" => values.Sodium, "fiber" => values.Fiber, _ => null
    };

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Signed(decimal value) => value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
}
