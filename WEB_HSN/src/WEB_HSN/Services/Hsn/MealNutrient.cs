using WEB_HSN.Dtos.Hsn;

namespace WEB_HSN.Services.Hsn;

public sealed record MealNutrient(string Label, string Unit, int Bit,
    Func<DietLogDetailDto, decimal?> Original, Func<DietLogDetailDto, decimal?> Deducted,
    Func<DietLogHistoryDto, decimal?> History, Func<NutritionTargetDto, decimal?> Target)
{
    public static IReadOnlyList<MealNutrient> All { get; } =
    [
        new("熱量", "kcal", 1, m => m.TotalCalories, m => m.DeductedCalories, h => h.TotalCalories, t => t.Calories),
        new("蛋白質", "g", 2, m => m.Protein, m => m.DeductedProtein, h => h.TotalProtein, t => t.Protein),
        new("碳水化合物", "g", 4, m => m.Carbs, m => m.DeductedCarbs, h => h.TotalCarbs, t => t.Carbs),
        new("脂肪", "g", 8, m => m.Fat, m => m.DeductedFat, h => h.TotalFat, t => t.Fat),
        new("鈉", "mg", 16, m => m.Sodium, m => m.DeductedSodium, h => h.TotalSodium, t => t.Sodium),
        new("膳食纖維", "g", 32, m => m.Fiber, m => m.DeductedFiber, h => h.TotalFiber, t => t.Fiber)
    ];

    public decimal? Net(DietLogDetailDto meal) =>
        MealNutritionDisplayPolicy.NetNullable(Original(meal), Deducted(meal), HasLeftover(meal));

    public static bool HasLeftover(DietLogDetailDto? meal) => meal?.IsLeftover == true || meal?.LeftoverWeight.HasValue == true;

    public IntakeTotal Sum(IEnumerable<DietLogDetailDto> meals)
    {
        decimal sum = 0;
        var known = 0;
        var count = 0;
        foreach (var meal in meals)
        {
            count++;
            if (Net(meal) is { } value) { sum += value; known++; }
        }
        return new(known > 0 ? sum : null, known, count);
    }
}

public sealed record IntakeTotal(decimal? Total, int Known, int Count)
{
    public bool Complete => Count > 0 && Count == Known;
    public string Display => Total?.ToString("0.##") ?? "—";
}

