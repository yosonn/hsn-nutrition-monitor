namespace WEB_HSN.Models.Hsn;

public static class NutritionPlan
{
    public const string DefaultGender = "M";
    public const int DefaultAge = 30;

    public static readonly (decimal Value, string Label)[] ActivityFactors =
    {
        (1.2m, "臥床 (1.2)"),
        (1.3m, "輕度活動 (1.3)"),
        (1.4m, "中度活動 (1.4)")
    };

    // 各活動因子的定義說明（供前端說明視窗使用）
    public static readonly (string Label, string Description)[] ActivityFactorDefinitions =
    {
        ("臥床 (1.2)", "幾乎整日臥床或久坐，無法自行下床活動，日常活動量極低。"),
        ("輕度活動 (1.3)", "可自行下床、室內走動及處理日常生活，少有規律運動。"),
        ("中度活動 (1.4)", "能正常外出活動或從事輕度勞動，並有規律運動習慣。")
    };

    public static readonly (decimal Value, string Label)[] StressFactors =
    {
        (1.0m,  "正常無疾病 (1.0)"),
        (1.1m,  "懷孕 (1.1)"),
        (1.4m,  "生長期 (1.4)"),
        (1.4m,  "哺乳 (1.4)"),
        (1.6m,  "敗血症 (1.4-1.8)"),
        (1.13m, "發燒 (1.13)"),
        (1.95m, "燒傷 (1.7-2.2)"),
        (1.2m,  "住院患者 (1.2)"),
        (1.35m, "用呼吸器 (1.2-1.5)"),
        (1.3m,  "小手術 (1.3)")
    };

    public static string? FindActivityLabel(decimal? value)
    {
        if (value is null) return null;
        foreach (var (v, label) in ActivityFactors)
            if (v == value.Value) return label;
        return value.Value.ToString("0.##");
    }

    public static string? FindStressLabel(decimal? value)
    {
        if (value is null) return null;
        foreach (var (v, label) in StressFactors)
            if (v == value.Value) return label;
        return value.Value.ToString("0.##");
    }

    public static decimal? CalculateBee(string? gender, decimal? heightCm, decimal? weightKg, int? age)
    {
        if (heightCm is null or <= 0 || weightKg is null or <= 0) return null;
        var a = age ?? DefaultAge;
        var isFemale = !string.IsNullOrEmpty(gender) && (gender.StartsWith("F", System.StringComparison.OrdinalIgnoreCase) || gender == "女");
        if (isFemale)
            return 655m + 9.6m * weightKg.Value + 1.8m * heightCm.Value - 4.7m * a;
        return 66m + 13.7m * weightKg.Value + 5m * heightCm.Value - 6.8m * a;
    }

    public static DailyNutritionGoal? Build(string? gender, decimal? heightCm, decimal? weightKg, int? age,
                                            decimal? activityFactor, decimal? stressFactor)
    {
        var bee = CalculateBee(gender, heightCm, weightKg, age);
        if (bee is null) return null;

        var af = activityFactor ?? 1.3m;
        var sf = stressFactor ?? 1.0m;
        var tee = bee.Value * af * sf;

        // 醣 52.5% / 蛋白質 16% / 脂肪 31.5%（中位數，糖尿病、肌少症、高蛋白患者亦適用）
        var carbsKcal   = tee * 0.525m;
        var proteinKcal = tee * 0.16m;
        var fatKcal     = tee * 0.315m;

        return new DailyNutritionGoal
        {
            Bee = System.Math.Round(bee.Value, 0),
            Tee = System.Math.Round(tee, 0),
            ActivityFactor = af,
            StressFactor = sf,
            Calories = System.Math.Round(tee, 0),
            CarbsGrams   = System.Math.Round(carbsKcal   / 4m, 0),
            ProteinGrams = System.Math.Round(proteinKcal / 4m, 0),
            FatGrams     = System.Math.Round(fatKcal     / 9m, 1),
            // 衛福部「國民飲食指標」：每日鈉攝取上限 2400 mg、膳食纖維 25-35 g（取中位數 30 g）
            SodiumMg     = 2400m,
            FiberGrams   = 30m
        };
    }
}

public class DailyNutritionGoal
{
    public decimal Bee { get; set; }
    public decimal Tee { get; set; }
    public decimal ActivityFactor { get; set; }
    public decimal StressFactor { get; set; }
    public decimal Calories { get; set; }
    public decimal CarbsGrams { get; set; }
    public decimal ProteinGrams { get; set; }
    public decimal FatGrams { get; set; }
    public decimal SodiumMg { get; set; }
    public decimal FiberGrams { get; set; }
}
