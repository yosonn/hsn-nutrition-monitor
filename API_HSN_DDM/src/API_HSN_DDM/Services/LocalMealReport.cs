using System.Text.Json;
using System.Text.RegularExpressions;
using API_HSN_DDM.Contracts;

namespace API_HSN_DDM.Services;

internal static class LocalMealReport
{
    internal const string KidneySource = HSN.FoodSafety.KidneyDietReference.Url;
    private static readonly (string Key, string Label, string Unit)[] Nutrients =
    [
        ("calories_kcal", "熱量", "kcal"), ("protein_g", "蛋白質", "g"), ("carbs_g", "碳水化合物", "g"),
        ("fat_g", "脂肪", "g"), ("sodium_mg", "鈉", "mg"), ("fiber_g", "膳食纖維", "g")
    ];

    private sealed record Meal(int? LogId, string Name, string[] Foods, JsonElement Nutrition,
        bool Estimated, bool HasLeftover);

    public static async Task<NutritionWorkflowResult> BuildAsync(NutritionWorkflowRequest request,
        LocalReportRanker ranker, CancellationToken cancellation)
    {
        using var records = JsonDocument.Parse(request.MealRecords);
        using var context = JsonDocument.Parse(request.ContextJson);
        var profile = context.RootElement;
        var daily = request.AnalysisScope == "daily";
        var disease = Labels(profile, "diseases").ToArray();
        var restrictions = Labels(profile, "restrictions").ToArray();
        var kidney = disease.Any(IsKidneyCondition);
        var watchSugar = disease.Any(label => ContainsAny(label, ["糖尿病", "高血糖"])) || restrictions.Contains("限醣飲食");
        var watchSodium = kidney || restrictions.Contains("低鈉飲食")
            || disease.Any(label => ContainsAny(label, ["高血壓", "心臟衰竭"]));
        var meals = records.RootElement.EnumerateArray().Select(record =>
        {
            var analysis = Property(record, "vlm_analysis");
            var name = Value(analysis, "food_name") ?? "已記錄餐點";
            var ingredients = Labels(analysis, "ingredients").Distinct().ToArray();
            return new Meal((int?)Number(record, "log_id"), Plain(name), ingredients.Append(name).Distinct().ToArray(),
                Property(analysis, "nutrition"), Number(analysis, "estimated_nutrients") is > 0,
                Property(record, "has_leftover").ValueKind == JsonValueKind.True || Number(record, "leftover_weight").HasValue);
        }).ToArray();
        if (meals.Length == 0) throw new LocalNutritionJobInputException();

        var conflictingMeals = (request.FoodConflicts ?? []).Where(conflict =>
            conflict.Kind == "allergy" || conflict.Action is "avoid" or "substitute").ToArray();
        bool AllowsAdjustment(Meal meal) => !conflictingMeals.Any(conflict => meal.LogId is not null
            ? conflict.LogId == meal.LogId
            : Plain(conflict.MealName ?? "") == meal.Name);

        var values = Nutrients.Select(field =>
        {
            var numbers = meals.Select(meal => Number(meal.Nutrition, field.Key)).OfType<decimal>().ToArray();
            return (Count: numbers.Length, Amount: numbers.Sum());
        }).ToArray();
        var goals = new[] { request.TargetTeeKcal, request.TargetProteinG, request.TargetCarbsG,
            request.TargetFatG, request.TargetSodiumMg, request.TargetFiberG };
        var approximate = meals.Any(meal => meal.Estimated) ? "約 " : "";
        var hasLeftover = meals.Any(meal => meal.HasLeftover);
        var comparisons = new List<string>();
        var actions = new List<string>();
        var sections = new List<string>();
        var seen = new HashSet<int>();

        void AddLimit(int index)
        {
            if (goals[index] is not > 0 || values[index].Count == 0) return;
            var amount = values[index].Amount;
            var goal = goals[index]!.Value;
            var nutrient = Nutrients[index];
            if (amount > goal)
            {
                var period = daily ? "今天已記錄的" : "這一餐的";
                comparisons.Add($"{period}{nutrient.Label} {approximate}{amount:0.##} {nutrient.Unit}，比你設的每日上限多 {amount - goal:0.##} {nutrient.Unit}。");
                var meal = meals.MaxBy(item => Number(item.Nutrition, nutrient.Key))!;
                if (AllowsAdjustment(meal)) actions.Add(Adjustment(meal, index));
                seen.Add(index);
            }
            else if (!daily && (index is 0 or 4 || (index == 2 && watchSugar)))
            {
                comparisons.Add($"這餐{nutrient.Label} {approximate}{amount:0.##} {nutrient.Unit}，約占每日目標 {amount / goal:P0}。");
                seen.Add(index);
            }
        }

        foreach (var index in new[] { 4, 0, 2, 3 }) AddLimit(index);

        if (daily)
        {
            foreach (var index in new[] { 1, 5 })
            {
                if (goals[index] is not > 0 || values[index].Count != meals.Length || values[index].Amount >= goals[index]) continue;
                var nutrient = Nutrients[index];
                comparisons.Add($"截至這些餐點，{nutrient.Label}距你設定的每日目標還有 {goals[index]!.Value - values[index].Amount:0.##} {nutrient.Unit}。");
                if (index == 5 && !kidney && !restrictions.Contains("軟質／流質飲食") && meals.Any(AllowsAdjustment))
                    actions.Add("可在原本的配菜裡增加符合你飲食設定的熟蔬菜。");
            }
        }

        var eligibleMeals = meals.Where(AllowsAdjustment).ToArray();
        var sodiumDish = eligibleMeals.FirstOrDefault(meal =>
            meal.Foods.Any(food => ContainsAny(food, ["湯", "滷", "醬", "醃", "泡麵"])));
        if (watchSodium && sodiumDish is not null && !actions.Any(action => action.Contains("鈉", StringComparison.Ordinal)))
            actions.Add(Adjustment(sodiumDish, 4));
        var carbDish = eligibleMeals.FirstOrDefault(meal => meal.Foods.Any(food => ContainsAny(food, ["飯", "麵", "粥", "吐司"])));
        if (watchSugar && carbDish is not null && !actions.Any(action => action.Contains(carbDish.Name, StringComparison.Ordinal)))
            actions.Add($"{carbDish.Name}可以先從主食份量調整，例如飯或麵少盛一些。");

        if (request.FoodConflicts is null)
        {
            var allergens = Labels(profile, "allergens").ToArray();
            var profileWarnings = meals.SelectMany(meal =>
                allergens.Where(label => meal.Foods.Any(food => Matches(label, food)))
                    .Select(label => $"{meal.Name}的紀錄提到過敏原（{Plain(label)}）。請勿食用含該食材的部分。")
                .Concat(restrictions.Where(label => meal.Foods.Any(food => Matches(label, food)))
                    .Select(label => $"{meal.Name}與你的飲食設定（{Plain(label)}）衝突，可改點符合設定的餐點。")))
                .Distinct().Take(8).ToArray();
            if (profileWarnings.Length > 0) sections.Add("### 飲食衝突\n\n- " + string.Join("\n- ", profileWarnings));
        }

        if (comparisons.Count > 0)
            sections.Add("### 和你的目標相比\n\n- " + string.Join("\n- ", comparisons));
        var totals = Nutrients.Select((field, index) => seen.Contains(index) || values[index].Count == 0
            ? null : $"{field.Label} {values[index].Amount:0.##} {field.Unit}").OfType<string>().ToArray();
        if (totals.Length > 0)
        {
            var intake = (daily ? "當日" : "本餐") + (hasLeftover ? "淨攝取" : "攝取");
            var title = comparisons.Count == 0 ? intake
                : (daily ? "其餘已記錄的營養" : "本餐其餘營養");
            var notes = (approximate.Length > 0 ? " 含照片估算。" : "") +
                (hasLeftover ? " 已扣除剩食。" : "");
            sections.Add($"### {title}\n\n{string.Join("、", totals)}。{notes}");
        }
        var ranked = await ranker.OrderAsync(request, meals.Select(meal => meal.Name).ToArray(),
            actions.Distinct().Take(4).ToArray(), cancellation);
        if (ranked.Count > 0)
        {
            var heading = daily ? "這些餐點可以怎麼調整" : "這餐可以怎麼調整";
            sections.Add($"### {heading}\n\n- " + string.Join("\n- ", ranked.Take(3)));
        }
        if (kidney && !(request.FoodConflicts ?? []).Any(conflict => conflict.SourceUrl == KidneySource))
            sections.Add($"### 個人飲食參考\n\n[NIDDK 慢性腎臟病飲食指南]({KidneySource})");

        var fallback = daily ? $"這天共有 {meals.Length} 筆餐點。" : $"本餐為{meals[0].Name}。";
        var counted = daily ? "今天已記錄的餐點" : meals[0].Name;
        var nutritionSummary = values[0].Count > 0
            ? $"{counted}{(hasLeftover ? "淨攝取" : "攝取")}{approximate}{values[0].Amount:0.##} kcal。" : fallback;
        var netIntake = !daily && hasLeftover && values[0].Count > 0 ? nutritionSummary : null;
        var summary = netIntake ?? comparisons.FirstOrDefault() ?? (ranked.Count > 0 ? ranked[0] : nutritionSummary);
        if (sections.Count == 0) sections.Add(fallback);
        return new() { SummaryText = summary, ReportText = string.Join("\n\n", sections), NetIntakeSentence = netIntake };
    }

    private static string Adjustment(Meal meal, int nutrient) => nutrient switch
    {
        4 when meal.Foods.Any(food => ContainsAny(food, ["湯", "滷", "醬", "泡麵"])) =>
            $"要少一點鈉，{meal.Name}可以少喝湯、少淋滷汁，或把醬料另外放。",
        4 => $"要少一點鈉，可以先從{meal.Name}的調味下手，沾醬和醃漬配料減量。",
        2 => $"今天要減少碳水，可先縮小{meal.Name}的飯、麵或其他主食份量。",
        3 => $"要少一點脂肪，可把{meal.Name}的油煎、油炸配料改用蒸煮，或減少加油量。",
        _ => $"想少一點熱量，下次可把{meal.Name}的份量減一些。"
    };

    internal static bool IsKidneyCondition(string label) => HSN.FoodSafety.KidneyDietReference.Applies(label);

    internal static bool Matches(string label, string food) => label switch
    {
        "魚類" => food == "魚" || ContainsAny(food, ["鮭魚", "鯖魚", "鮪魚", "鱈魚", "虱目魚", "鯛魚", "魚排", "魚肉"]),
        "甲殼類（蝦、蟹）" => food.Contains('蝦') || food.Contains('蟹'),
        "螺貝類" => ContainsAny(food, ["螺", "蛤蜊", "蚵", "牡蠣", "干貝", "淡菜", "貝類"]),
        "大豆" => ContainsAny(food, ["大豆", "豆腐", "豆乾", "豆漿", "毛豆", "黃豆", "味噌", "醬油"]),
        "牛奶與乳製品" or "乳糖不耐" => ContainsAny(food, ["牛奶", "乳酪", "奶油", "起司", "乳清", "優格", "鮮奶"]),
        "含麩質穀物（小麥、大麥）" => HSN.FoodSafety.FoodSafetyMatcher.RecipeHasConflict(
            [["小麥", "大麥", "麵粉", "吐司", "麵包", "麵條", "麵筋", "牛肉麵", "烏龍麵", "麵線", "饅頭", "蛋餅"]], [food]),
        "不吃牛肉" => ContainsAny(food, ["牛肉", "牛腩", "牛筋", "牛舌", "牛排", "牛小排", "牛絞肉", "牛尾", "牛肚", "牛腱"]),
        "不吃豬肉" => ContainsAny(food, ["豬", "叉燒", "排骨", "五花肉", "火腿", "培根", "焢肉", "爌肉", "控肉"]),
        "不吃內臟" => ContainsAny(food, ["內臟", "豬肝", "雞肝", "大腸", "豬心", "腰子"]),
        "不吃生食" => ContainsAny(food, ["生食", "生魚片", "生蠔", "生蛋", "生菜"]),
        _ => food.Contains(label, StringComparison.Ordinal)
    };

    private static bool ContainsAny(string text, string[] terms) => terms.Any(term => text.Contains(term, StringComparison.Ordinal));

    internal static string Plain(string text) => Regex.Replace(text, @"[\r\n<>\[\]()*\x60#\\]", " ").Trim();

    internal static JsonElement Property(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var found) ? found : default;

    private static string? Value(JsonElement value, string name) =>
        Property(value, name) is { ValueKind: JsonValueKind.String } found ? found.GetString() : null;

    internal static decimal? Number(JsonElement value, string name) =>
        Property(value, name) is { ValueKind: JsonValueKind.Number } found && found.TryGetDecimal(out var amount) ? amount : null;

    internal static IEnumerable<string> Labels(JsonElement value, string name) =>
        Property(value, name) is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!).Where(label => label.Length > 0)
            : [];
}

