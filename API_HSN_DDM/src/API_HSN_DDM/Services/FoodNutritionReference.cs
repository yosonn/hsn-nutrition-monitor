using API_HSN_DDM.Contracts;

namespace API_HSN_DDM.Services;

internal sealed record FoodNutritionReference(string Source, FoodNutritionReference.Amounts Per100Grams, params string[] Names)
{
    internal sealed record Amounts(decimal? Calories, decimal? Protein, decimal? Carbs, decimal? Fat, decimal? Sodium, decimal? Fiber);
    internal static readonly FoodNutritionReference OrangeJuice = new("食藥署 O0100401 以 100% 柳橙汁估算",
        new(47, 0.6m, 10.7m, 0.3m, 8, 0.3m), "柳橙汁", "柳丁汁", "橙汁", "鮮榨柳橙汁", "100%柳橙汁", "柳橙汁(100%)", "柳橙汁（100%）");
    internal static readonly FoodNutritionReference OrangeDrink = new("食藥署 O0100301 柳橙汁（非原汁）",
        new(50, 0.1m, 12.3m, 0.1m, 22, 0), "柳橙汁(非原汁)", "柳橙汁（非原汁）");
    internal static readonly FoodNutritionReference RawAnchovy = new("USDA FoodData Central 174182 生歐洲鯷魚",
        new(131, 20.35m, 0, 4.84m, 104, 0), "生鯷魚");
    internal static readonly FoodNutritionReference CannedAnchovy = new("USDA FoodData Central 174183 瀝油後的歐洲鯷魚罐頭",
        new(210, 28.89m, 0, 9.71m, 3668, 0), "油漬鯷魚罐頭", "油浸鯷魚罐頭", "鯷魚油漬罐頭");
    internal static readonly FoodNutritionReference UnspecifiedAnchovy = new(
        "USDA FoodData Central 174182 歐洲鯷魚基礎成分（未計入調味或醃漬）",
        RawAnchovy.Per100Grams with { Sodium = null }, "鯷魚", "白鯷魚", "油淋鯷魚", "油漬鯷魚", "油浸鯷魚",
        "醃鯷魚", "醃漬鯷魚", "醋漬鯷魚", "油醋鯷魚", "烤鯷魚", "煎鯷魚", "鯷魚罐頭");

    // USDA FNDDS 2021–2023 (FoodData Central, survey_food_csv_2024-10-31).
    // FDC ids describe nutrient proxies only. Never add the ingredients of a
    // reference recipe to the visible foods or use them as allergen evidence.
    // FNDDS 2021–2023, CSV 2024-10, "Fish, cooked, as ingredient".
    // Exact edible-ingredient labels only. Do not classify fish balls, broths,
    // raw fish or named species as the unspecified prepared ingredient.
    internal static readonly FoodNutritionReference CookedFishIngredient = new(
        "USDA FNDDS 2710783 魚肉（以一般熟魚肉食材估算）", new(82, 19.37m, 0, .56m, 115, 0),
        "魚肉", "熟魚肉");
    internal static readonly FoodNutritionReference DryCookedFish = new(
        "USDA FNDDS 2706225 未指定魚種，以乾熱烹調魚肉估算", new(208, 23, .01m, 12.39m, 307, 0),
        "煎魚", "香煎魚", "乾煎魚", "煎魚片", "烤魚", "烤魚片", "烤鮮魚");
    internal static readonly FoodNutritionReference SteamedFish = new(
        "USDA FNDDS 2706228 未指定魚種的蒸魚", new(171, 23.41m, 0, 8.11m, 191, 0), "清蒸魚", "蒸魚", "清蒸魚片");
    internal static readonly FoodNutritionReference MisoSoup = new(
        "USDA FNDDS 2707455 味噌湯或豆腐湯", new(24, 2.21m, 2.3m, .85m, 467, .6m), "味噌湯", "豆腐味噌湯", "味噌豆腐湯");
    internal static readonly FoodNutritionReference Strawberry = new(
        "食藥署 D1400101 草莓", new(39, 1, 9.3m, .2m, 7, 1.8m), "草莓", "新鮮草莓");
    internal static readonly FoodNutritionReference Pancakes = new(
        "USDA FNDDS 2708304 以原味美式鬆餅估算", new(282, 7.41m, 35.32m, 12.07m, 508, 2.1m), "美式鬆餅", "美式煎餅", "熱香餅");
    internal static readonly FoodNutritionReference Waffle = new(
        "USDA FNDDS 2708325 格子鬆餅", new(373, 8.7m, 41.5m, 18.82m, 597, 2.5m), "格子鬆餅", "格子鬆餅片", "華夫餅");

    private static readonly FoodNutritionReference CheesePizza = new(
        "USDA SR Legacy 170317 起司披薩（一般餅皮）", new(268,10.36m,29.02m,12.28m,447,2.2m), "起司披薩", "乳酪披薩");
    private static readonly FoodNutritionReference MeatPizza = new(
        "USDA SR Legacy 170715 肉類蔬菜披薩（一般餅皮）", new(276,11.28m,25.14m,14.43m,555,2.2m), "火腿披薩","臘腸披薩","培根披薩");
    private static readonly FoodNutritionReference Hamburger = new(
        "USDA FNDDS 2706920 一般漢堡", new(288, 17.51m, 20.68m, 14.38m, 355, .7m), "漢堡", "牛肉漢堡", "美式漢堡");
    private static readonly FoodNutritionReference Cheeseburger = new(
        "USDA FNDDS 2706888 起司漢堡", new(296, 17.87m, 18.71m, 16.15m, 438, .6m), "起司漢堡", "起司牛肉漢堡", "牛肉起司漢堡");
    private static readonly FoodNutritionReference ChocolateCookie = new(
        "USDA FNDDS 2707909 巧克力豆餅乾", new(492, 5.1m, 65.36m, 24.72m, 311, 2), "巧克力餅乾", "巧克力豆餅乾");
    private static readonly FoodNutritionReference[] Cakes =
    [
        new("食藥署 Q0900201 以海綿蛋糕估算", new(344, 5.1m, 40.2m, 18.1m, 208, 2.5m), "蛋糕", "海綿蛋糕", "鮮奶油蛋糕", "水果蛋糕"),
        new("食藥署 Q0900101 乳酪蛋糕", new(296, 7, 19.1m, 21.3m, 153, .7m), "起司蛋糕", "乳酪蛋糕"),
        new("食藥署 Q0900401 原味蜂蜜蛋糕", new(346, 6.5m, 47.4m, 14.5m, 76, .6m), "蜂蜜蛋糕"),
        new("食藥署 Q0900701 黑森林蛋糕", new(277, 4.2m, 25, 17.8m, 76, 1.6m), "黑森林蛋糕")
    ];

    // A sandwich or a pastry can be one serving even when the model lists
    // its filling. Do not collapse a side dish, a drink or an unrecognised item.
    internal static FoodNutritionReference? WholeServing(string title, string[] labels)
    {
        if (title is "披薩" or "比薩" || CheesePizza.Names.Contains(title) || MeatPizza.Names.Contains(title))
        {
            if (!labels.All(x => x==title || x is "比薩" or "披薩" or "餅皮" or "起司" or "乳酪" or "起司絲" or
                "火腿" or "臘腸" or "培根" or "番茄" or "番茄醬" or "洋蔥" or "青椒" or "蘑菇" or "甜椒" or "橄欖")) return null;
            if (MeatPizza.Names.Contains(title) || labels.Any(x => x is "火腿" or "臘腸" or "培根")) return MeatPizza;
            if (CheesePizza.Names.Contains(title) || labels.Any(x => x is "起司" or "乳酪" or "起司絲")) return CheesePizza;
            return null;
        }
        if (Hamburger.Names.Contains(title) || Cheeseburger.Names.Contains(title))
        {
            if (!labels.All(x => Hamburger.Names.Contains(x) || Cheeseburger.Names.Contains(x) ||
                x is "麵包" or "漢堡麵包" or "漢堡包" or "肉餅" or "牛肉" or "牛肉餅" or "牛絞肉" or "起司" or "起司片"
                or "乳酪" or "番茄" or "生菜" or "萵苣" or "酸黃瓜" or "洋蔥" or "紫洋蔥" or "醬料" or "番茄醬" or "美乃滋")) return null;
            return Cheeseburger.Names.Contains(title) || labels.Any(x => Cheeseburger.Names.Contains(x) ||
                x is "起司" or "起司片" or "乳酪") ? Cheeseburger : Hamburger;
        }
        if (ChocolateCookie.Names.Contains(title) && labels.All(x => ChocolateCookie.Names.Contains(x)
            || x is "巧克力豆" or "巧克力" or "餅乾" or "奶油" or "麵粉" or "糖" or "雞蛋")) return ChocolateCookie;
        var cake = Cakes.FirstOrDefault(c => c.Names.Contains(title));
        return cake != null && labels.All(x => cake.Names.Contains(x)
            || x is "蛋糕" or "奶油" or "鮮奶油" or "乳酪" or "起司" or "蛋糕體" or "巧克力" or "草莓" or "芒果" or "水果"
                  or "藍莓" or "櫻桃" or "鮮果" or "麵粉" or "雞蛋" or "蜂蜜" or "糖") ? cake : null;
    }

    // TFDA 資料集 8543（20_2.csv），以整合編號追溯樣品。無對應菜色時保留未知。
    private static readonly FoodNutritionReference[] References =
    [
        new("USDA FoodData Central 175168 無額外調味之熟大西洋鮭魚",
            new(206, 22.10m, 0, 12.35m, 61, 0), "鮭魚", "鮭魚排", "鮭魚片", "熟鮭魚", "烤鮭魚", "香煎鮭魚", "煎鮭魚", "煎鮭魚排", "烤鮭魚排", "蒸鮭魚", "水煮鮭魚"),
        new("食藥署 A0550601 白飯", new(183, 3.1m, 41, 0.3m, 2, 0.6m), "白飯", "白米飯"),
        new("USDA FoodData Central 168875 熟糙米飯", new(112, 2.32m, 23.51m, 0.83m, 1, 1.8m), "糙米飯"),
        new("USDA FoodData Central 168914 熟米粉", new(108, 1.79m, 24.01m, 0.2m, 19, 1), "米粉", "熟米粉"),
        new("USDA FoodData Central 175120 乾熱烹調大西洋鯖魚", new(262, 23.85m, 0, 17.81m, 83, 0), "鯖魚", "烤鯖魚"),
        new("食藥署 J0416501 秋刀魚（纖維參考USDA 173672）", new(277, 18.8m, 4.1m, 21.8m, 55, 0m), "秋刀魚", "烤秋刀魚"),
        RawAnchovy,
        OrangeJuice,
        OrangeDrink,
        CannedAnchovy,
        UnspecifiedAnchovy,
        new("USDA FoodData Central 174031 熟牛絞肉餅（90% 瘦肉）", new(217, 26.11m, 0, 11.75m, 68, 0), "牛絞肉", "絞牛肉", "牛肉末", "牛肉餅"),
        new("USDA FoodData Central 169192 熟豬絞肉（84% 瘦肉）", new(289, 26.69m, 0.58m, 20.04m, 89, 0), "豬絞肉", "豬肉末", "碎豬肉"),
        new("USDA FoodData Central 171975 濕熱烹調蛤蜊", new(148, 25.55m, 5.13m, 1.95m, 1202, 0), "蛤蜊", "水煮蛤蜊"),
        new("USDA FoodData Central 169967 無鹽水煮青花菜", new(35, 2.38m, 7.18m, 0.41m, 41, 3.3m), "青花菜"),
        new("食藥署 R4700203 小方豆干", new(155, 17.4m, 3.5m, 8.6m, 116, 3.3m), "豆乾", "小方豆乾"),
        new("食藥署 E0400101 白蘿蔔", new(14, 0.7m, 3.3m, 0.1m, 27, 1.1m), "白蘿蔔"),
        new("食藥署 E62001 去皮冬瓜平均值", new(9, 0.4m, 2.4m, 0.1m, 2, 1.1m), "冬瓜"),
        new("食藥署 R0700101 肉圓", new(136, 3.1m, 27.3m, 1.6m, 217, 0.3m), "肉圓"),
        new("食藥署 R3000301 蚵仔煎", new(192, 4.9m, 19.7m, 10.4m, 479, 0.5m), "蚵仔煎"),
        new("食藥署 D32004 蘋果平均值（混色）", new(51, 0.2m, 13.9m, 0.1m, 1, 1.3m), "蘋果"),
        new("食藥署 D08001 北蕉平均值", new(85, 1.5m, 22.1m, 0.1m, 0, 1.6m), "香蕉"),
        new("食藥署 D15002 芭樂平均值（白肉）", new(40, 0.7m, 10.2m, 0.1m, 1, 3.5m), "芭樂", "白心芭樂", "白肉芭樂"),
        new("食藥署 D21002 芒果平均值（西洋種）", new(50, 0.6m, 13, 0.2m, 5, 1.2m), "芒果"),
        new("食藥署 C0405101 生核桃", new(667, 15.4m, 11.2m, 67.9m, 5, 6.2m), "生核桃", "核桃", "核桃仁", "原味核桃"),
        new("USDA FoodData Central 171890 原味沖煮黑咖啡", new(1, 0.12m, 0, 0.02m, 2, 0), "黑咖啡", "無糖黑咖啡"),
        new("USDA Standard Reference 14096 紅葡萄酒", new(85, 0.07m, 2.61m, 0, 4, 0), "紅酒", "紅葡萄酒"),
        new("USDA Standard Reference 09130 無額外加糖的葡萄汁", new(60, 0.37m, 14.77m, 0.13m, 5, 0.2m), "葡萄汁", "葡萄果汁"),
        new("食藥署 R2400201 白饅頭", new(248, 8.1m, 51.3m, 1.2m, 182, 1.1m), "白饅頭"),
        new("食藥署 R3000101 油條", new(551, 10.1m, 37.3m, 40.2m, 341, 1.6m), "油條"),
        new("食藥署 R0100101 廣東粥", new(81, 4.9m, 9.1m, 2.8m, 271, 0.2m), "廣東粥"),
        new("食藥署 R5101101 滷豬腳", new(237, 28.4m, 0, 15.4m, 187, null), "滷豬腳"),
        new("食藥署 J0414809 煎鯖魚", new(403, 20, 0, 35.9m, 86, null), "煎鯖魚", "香煎鯖魚"),
        new("食藥署 R5000301 鹹豆漿", new(37, 3.5m, 1.7m, 1.8m, 198, 0.1m), "鹹豆漿"),
        new("食藥署 R5000101 豆漿", new(60, 3.2m, 9, 1.3m, 36, 2.1m), "豆漿"),
        new("食藥署 H1150201 無糖豆漿", new(32, 3.6m, 0.7m, 1.9m, 2, 1.3m), "無糖豆漿", "豆漿(無糖)"),
        new("食藥署 L01021 全脂鮮乳平均值", new(63, 3.1m, 4.8m, 3.6m, 37, 0), "全脂鮮乳"),
        new("食藥署 E2100101 大蒜", new(122, 6.7m, 26.4m, 0.2m, 4, 4.2m), "蒜頭", "大蒜", "蒜瓣"),
        new("食藥署 K0111101 雞水煮蛋（纖維參考USDA 173424）", new(144, 14, 1.7m, 9.2m, 124, 0), "水煮蛋", "水煮雞蛋", "半熟水煮蛋"),
        new("食藥署 K0120101 市售雞滷蛋（纖維參考USDA 173424）", new(191, 15.7m, 6.4m, 11.4m, 583, 0), "滷蛋", "雞滷蛋"),
        new("食藥署 E30001 甘藍平均值", new(23, 1.3m, 4.8m, 0.1m, 11, 1.1m), "高麗菜", "炒高麗菜"),
        new("食藥署 H1000301 冷凍菜豆莢", new(57, 3.4m, 10.8m, 0.1m, 2, 2.5m), "四季豆", "豆角"),
        new("食藥署 E74004 紅色小番茄平均值", new(33, 0.9m, 7.4m, 0.2m, 6, 1.7m), "小番茄", "聖女番茄"),
        CookedFishIngredient, DryCookedFish, SteamedFish, MisoSoup, Strawberry, Pancakes, Waffle,
        new("食藥署 R2201501 熟高麗菜水餃", new(199, 7.4m, 19.7m, 10.1m, 301, 1.8m), "水餃", "高麗菜水餃"),
        new("食藥署 J21009 白對蝦平均值", new(99, 21.3m, 0m, 0.9m, 210, 0m), "白蝦", "白對蝦", "白蝦肉"),
        new("食藥署 B0400401 紅肉甘藷", new(114, 1.8m, 25.4m, 0.2m, 42, 2.4m), "地瓜", "烤地瓜", "甘藷"),
        new("USDA SR28 NDB 27001 餐廳酸辣湯", new(39, 2.58m, 4.35m, 1.21m, 376, 0.5m), "酸辣湯")
    ];

    public static FoodNutritionReference? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var key = HSN.FoodSafety.FoodLookupTerms.Canonical(name.Trim());
        return References.FirstOrDefault(reference => reference.Names.Contains(key, StringComparer.Ordinal));
    }

    public NutritionValues Estimate(decimal? grams)
    {
        decimal? Scale(decimal? value) => grams is > 0 and <= 3000 && value.HasValue
            ? Math.Round(value.Value * grams.Value / 100m, 2, MidpointRounding.AwayFromZero)
            : null;
        return new NutritionValues
        {
            CaloriesKcal = Scale(Per100Grams.Calories),
            ProteinG = Scale(Per100Grams.Protein),
            CarbsG = Scale(Per100Grams.Carbs),
            FatG = Scale(Per100Grams.Fat),
            SodiumMg = Scale(Per100Grams.Sodium),
            FiberG = Scale(Per100Grams.Fiber)
        };
    }
}
