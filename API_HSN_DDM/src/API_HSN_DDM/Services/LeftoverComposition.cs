using System.Text.RegularExpressions;
using System.Text.Json;
using API_HSN_DDM.Dtos.Hsn;
using HSN.Leftovers;

namespace API_HSN_DDM.Services;

internal static class LeftoverComposition
{
    private const int MaxFoods = 16;
    private enum Role { Starch, Main, Egg, Side, Soup, Drink, Other }
    private sealed record Component(string Name, Role Role, params string[] Aliases);
    internal sealed record Food(string Name, decimal Share, FoodNutritionReference? Reference, bool ExcludedFromNutrition = false);

    private static readonly Component[] Components =
    [
        new("糙米飯", Role.Starch, "糙米", "珍珠糙米"),
        new("白飯", Role.Starch, "白米", "米飯", "白米飯", "飯粒"),
        new("米粉", Role.Starch, "米線"),
        new("麵線", Role.Starch),
        new("麵條", Role.Starch, "烏龍麵", "寬麵", "拉麵", "細麵"),
        new("地瓜", Role.Starch, "甘藷", "紅薯", "番薯"),
        new("水餃", Role.Starch, "餃子", "水煮餃"),
        new("蛋餅", Role.Starch, "煎蛋捲", "煎蛋卷"),
        new("蚵仔煎", Role.Main, "蠔仔煎", "牡蠣煎"),
        new("雞腿", Role.Main, "帶骨禽肉", "棒棒腿"),
        new("雞胸肉", Role.Main, "雞胸"),
        new("雞肉", Role.Main, "雞排", "炸雞"),
        new("鴨腿", Role.Main),
        new("鴨肉", Role.Main, "燒鴨", "鴨胸"),
        new("牛絞肉", Role.Main, "牛肉末"),
        new("牛肉", Role.Main, "牛腱", "牛腩", "牛排"),
        new("豬絞肉", Role.Main, "豬肉末"),
        new("豬排骨", Role.Main, "排骨", "豬肋排", "排骨酥"),
        new("豬排", Role.Main, "炸豬排"),
        new("豬肉", Role.Main, "滷肉", "爌肉", "焢肉"),
        new("鯖魚", Role.Main, "青花魚"),
        new("秋刀魚", Role.Main),
        new("鮭魚", Role.Main, "三文魚"),
        new("白蝦", Role.Main, "白對蝦", "蝦仁", "蝦肉", "鮮蝦", "白灼蝦", "煮蝦", "蝦子", "大蝦"),
        new("豆乾", Role.Main, "豆干"),
        new("豆腐", Role.Main),
        new("滷蛋", Role.Egg, "雞滷蛋"),
        new("水煮蛋", Role.Egg, "水煮雞蛋", "溏心蛋", "糖心蛋"),
        new("煎蛋", Role.Egg, "荷包蛋", "太陽蛋"),
        new("雞蛋", Role.Egg),
        new("四季豆", Role.Side, "豆角", "菜豆", "長豆", "綠色豆莢"),
        new("高麗菜", Role.Side, "包心菜", "甘藍", "炒白菜"),
        new("青花菜", Role.Side, "西蘭花", "綠花椰菜"),
        new("青江菜", Role.Side, "小白菜", "上海青"),
        new("紅蘿蔔", Role.Side, "胡蘿蔔"),
        new("冬瓜", Role.Side),
        new("小番茄", Role.Side, "櫻桃番茄", "聖女番茄", "小西紅柿", "番茄"),
        new("小黃瓜", Role.Side, "小胡瓜", "黃瓜"),
        new("泡菜", Role.Side),
        new("菇類", Role.Side, "香菇", "杏鮑菇"),
        new("青菜", Role.Side, "蔬菜", "葉菜"),
        new("酸辣湯", Role.Soup),
        new("高湯", Role.Soup, "湯汁", "湯底", "清湯"),
        new("無糖豆漿", Role.Drink),
        new("豆漿", Role.Drink, "豆奶"),
        new("全脂鮮乳", Role.Drink, "牛奶", "鮮乳", "鮮奶"),
        new("飲品", Role.Drink, "飲料", "白色飲品", "乳白色飲品"),
    ];
    private static readonly Regex CookedNoodles = new("牛肉麵|湯麵|拉麵|烏龍麵|陽春麵|擔仔麵|" + MixedMealNutritionReference.VermicelliPattern + "湯", RegexOptions.Compiled);
    private static readonly Regex NonPortion = new("^(配菜|主菜|主食|配料|調味|調味料|佐料|肉類|醬汁|鹽|胡椒|蔥|青蔥|蔥花|九層塔|羅勒|蒜末|薑片|薑末|薑絲)$",
        RegexOptions.Compiled);

    internal static bool IsNonPortion(string label) => NonPortion.IsMatch(label);

    internal static bool IsPreparedDish(string title, string? ingredients) =>
        new[] { "水餃", "水煮餃", "餃子", "蚵仔煎", "蠔仔煎", "牡蠣煎" }.Any(label =>
            title.Contains(label, StringComparison.Ordinal) || ingredients?.Contains(label, StringComparison.Ordinal) == true);

    private static bool ServedSeparately(Component part) => part.Role is Role.Soup or Role.Drink ||
        part.Name is "滷蛋" or "水煮蛋" or "煎蛋" or "滷豆乾" or "豬排" or "雞腿" or "鴨腿" or "鮭魚" or "鯖魚"
            or "小黃瓜" or "白飯" or "糙米飯" or "麵條" or "地瓜" or "玉米" or "水果" or "葡萄柚" or "蘋果" or "香蕉";

    public static IReadOnlyList<Food> Plan(DietLogDetailDto meal)
    {
        var title = meal.MealName ?? "";
        if (MixedMealNutritionReference.WholeServing(title, meal.Ingredients) is { } serving)
            return [new Food(title, 1m, serving)];
        if (MixedMealNutritionReference.FruitPancakePlan(title, meal.Ingredients) is { } plate) return plate;
        if (MixedMealNutritionReference.CookedPlate(title, meal.Ingredients) is { } cooked) return cooked;
        if (MixedMealNutritionReference.TryAdditionalPlate(title,meal.Ingredients,out var extra) && extra is not null) return extra;
        var note = DrinkNotInOriginal(meal.WarningsJson);
        var parts = (meal.Ingredients ?? "").Split(['、', '，', ',', '；', ';', '｜', '\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(label => label.Length <= 32 && !NonPortion.IsMatch(label))
            .Select(label => Classify(MixedMealNutritionReference.NormalizeIngredient(label, title)))
            .ToList();

        if (title.Contains("蛋餅", StringComparison.Ordinal) || title.Contains("煎蛋捲", StringComparison.Ordinal)
            || title.Contains("煎蛋卷", StringComparison.Ordinal))
        {
            var drinks = parts.Where(part => part.Role == Role.Drink).ToList();
            if (drinks.Count == 0 && Components.FirstOrDefault(part => part.Role == Role.Drink && Contains(part, title)) is { } drink)
                drinks.Add(drink);
            parts = [Classify("蛋餅"), .. drinks];
        }
        else if (IsPreparedDish(title,meal.Ingredients))
        {
            // Composite references already include the filling and soup contents.
            // Still keep independent servings such as an egg or another side.
            var plated = parts.Where(p=>p.Name is "水餃" or "蚵仔煎").ToList();
            if (title.Contains("水餃", StringComparison.Ordinal) || title.Contains("水煮餃", StringComparison.Ordinal)
                || title.Contains("餃子",StringComparison.Ordinal)) plated.Add(Classify("水餃"));
            if (title.Contains("蚵仔煎", StringComparison.Ordinal) || title.Contains("蠔仔煎", StringComparison.Ordinal)
                || title.Contains("牡蠣煎",StringComparison.Ordinal)) plated.Add(Classify("蚵仔煎"));
            plated.AddRange(parts.Where(ServedSeparately));
            if (title.Contains("酸辣湯", StringComparison.Ordinal)) plated.Add(Classify("酸辣湯"));
            parts = plated;
        }
        else
        {
            if (CookedNoodles.IsMatch(title))
            {
                if (!parts.Any(part => part.Role == Role.Starch))
                    parts.Insert(0, Classify(MixedMealNutritionReference.HasVermicelli(title) ? "米粉" : "麵條"));
                if (!title.Contains("乾", StringComparison.Ordinal) && !parts.Any(part => part.Role == Role.Soup))
                    parts.Add(Classify("高湯"));
            }
            else if (!parts.Any(part => part.Role == Role.Starch) && title.Contains("飯", StringComparison.Ordinal))
            {
                parts.Insert(0, Classify(title.Contains("糙米", StringComparison.Ordinal) ? "糙米飯" : "白飯"));
            }
            if (!parts.Any(part => part.Role == Role.Main) && Classify(title) is { Role: Role.Main } main)
                parts.Add(main);
        }

        if (parts.Count == 0 && title.Length is > 0 and <= 32 && title is not ("未辨識餐點" or "已記錄餐點"))
            parts.Add(Classify(title));
        var unique = parts.DistinctBy(part => part.Name).ToArray();
        if (unique.Length > MaxFoods) return [];
        var slots = unique.GroupBy(part => part.Role).ToDictionary(group => group.Key, group => group.Count());
        var total = slots.Keys.Sum(Share);
        var breakfast = unique.Length == 2 && unique[0].Name == "蛋餅" && unique[1].Role == Role.Drink;
        return unique.Select(part =>
        {
            // Shares describe a typical starting portion. The photo supplies each food's uneaten fraction.
            var share = breakfast ? (part.Role == Role.Drink
                ? MixedMealNutritionReference.DrinkServingGrams : MixedMealNutritionReference.PancakeServingGrams)
                / (MixedMealNutritionReference.DrinkServingGrams + MixedMealNutritionReference.PancakeServingGrams)
                : (decimal)Share(part.Role) / total / slots[part.Role];
            return new Food(part.Name, share, MixedMealNutritionReference.FindComponent(part.Name),
                note && part.Name == "飲品");
        }).ToArray();
    }

    public static LeftoverComponentDto[] Allocate(
        IReadOnlyList<Food> foods, LeftoverAmounts original, IReadOnlyList<decimal?>? percents)
    {
        decimal?[] Distribution(decimal? total, Func<FoodNutritionReference.Amounts, decimal?> read)
        {
            if (!total.HasValue) return new decimal?[foods.Count];
            if (foods.Count == 1) return [total];
            if (total == 0m) return foods.Select(_ => (decimal?)0m).ToArray();

            var basis = foods.Select(food => food.ExcludedFromNutrition ? 0m
                : food.Reference is { } reference ? read(reference.Per100Grams) * food.Share : null).ToArray();
            var sum = basis.Sum();
            if (basis.Any(value => !value.HasValue) || sum is not > 0)
                return new decimal?[foods.Count];
            // Match the original logged total for each nutrient while assigning its contribution by food.
            return basis.Select(value => total * value / sum).ToArray();
        }

        var calories = Distribution(original.Calories, x => x.Calories);
        var protein = Distribution(original.Protein, x => x.Protein);
        var carbs = Distribution(original.Carbs, x => x.Carbs);
        var fat = Distribution(original.Fat, x => x.Fat);
        var sodium = Distribution(original.Sodium, x => x.Sodium);
        var fiber = Distribution(original.Fiber, x => x.Fiber);

        return foods.Select((food, index) => new LeftoverComponentDto(food.Name,
            percents?.Count == foods.Count && percents[index] is >= 0 and <= 100 ? percents[index] : null,
            new(original.Weight * food.Share, calories[index], protein[index], carbs[index], fat[index], sodium[index], fiber[index])))
            .ToArray();
    }

    public static IReadOnlyList<decimal?> Reconcile(IReadOnlyList<Food> foods, IReadOnlyList<decimal?> percents,
        IReadOnlyList<bool>? observed, int? wholePhotoPercent)
    {
        if (observed?.Count != foods.Count || percents.Count != foods.Count ||
            percents.Any(x => x is null) || wholePhotoPercent is not (> 0 and < 100)) return percents;

        decimal counted = 0, estimated = 0;
        for (var i = 0; i < foods.Count; i++)
        {
            var share = percents[i]!.Value * foods[i].Share;
            if (observed[i]) counted += share;
            else estimated += share;
        }
        // A second overall view can catch implausibly high volume readings. Keep direct counts and verified absences.
        if (estimated == 0m || counted + estimated <= wholePhotoPercent + 15m || counted >= wholePhotoPercent + 5m)
            return percents;
        var correction = (wholePhotoPercent.Value + 5m - counted) / estimated;
        return percents.Select((value, index) => observed[index] ? value
            : (decimal?)Math.Round(value!.Value * correction, MidpointRounding.AwayFromZero)).ToArray();
    }

    private static bool Contains(Component component, string value) =>
        (component.Name == "米粉" ? MixedMealNutritionReference.HasVermicelli(value)
            : value.Contains(component.Name, StringComparison.Ordinal)) ||
        component.Aliases.Any(alias => value.Contains(alias, StringComparison.Ordinal));

    private static Component Classify(string label)
    {
        if (MixedMealNutritionReference.IsFlourLabel(label)) return new(label, Role.Other);
        if (FoodNutritionReference.CookedFishIngredient.Names.Contains(label) ||
            FoodNutritionReference.DryCookedFish.Names.Contains(label) || FoodNutritionReference.SteamedFish.Names.Contains(label))
            return new(label, Role.Main);
        if (FoodNutritionReference.MisoSoup.Names.Contains(label)) return new(label, Role.Soup);
        if (FoodNutritionReference.Pancakes.Names.Contains(label) || FoodNutritionReference.Waffle.Names.Contains(label))
            return new(label, Role.Starch);
        if (label is "無糖綠茶" or "無糖紅茶" or "無糖黑咖啡" or "黑咖啡" or "100%柳橙汁" or "柳橙汁")
            return new(label, Role.Drink);
        if (label is "馬鈴薯" or "馬鈴薯片" or "馬鈴薯塊" or "洋芋片") return new(label, Role.Starch);
        if (label is "球芽甘藍" or "抱子甘藍" or "櫛瓜" or "綠櫛瓜" or "酪梨" or "酪梨片") return new(label, Role.Side);
        if (label == "煮蛋") return new("水煮蛋", Role.Egg);
        if (label == "煎培根") return new(label, Role.Main);
        if (label is "肉丸" or "肉丸子") return new(label, Role.Main);
        if (label == "蝦") return new("白蝦", Role.Main);
        if (label is "麵" or "熟麵") return new("麵條", Role.Starch);
        return Components.FirstOrDefault(part => part.Name == label || part.Aliases.Contains(label, StringComparer.Ordinal))
            ?? Components.FirstOrDefault(part => Contains(part, label))
            ?? new Component(label, Role.Other);
    }

    private static bool DrinkNotInOriginal(string? json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        try
        {
            return JsonSerializer.Deserialize<string[]>(json)?.Contains(
                MealNutritionEstimator.UnidentifiedPancakeDrinkNote, StringComparer.Ordinal) == true;
        }
        catch (JsonException) { return false; }
    }

    private static int Share(Role role) => role switch
    {
        Role.Starch => 45, Role.Main => 35, Role.Egg => 14, Role.Side => 26,
        Role.Soup => 40, Role.Drink => 45, _ => 18
    };
}
