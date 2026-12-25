using System.Text;
using System.Text.RegularExpressions;
using API_HSN_DDM.Contracts;

namespace API_HSN_DDM.Services;

internal static partial class MixedMealNutritionReference
{
    // Match the cooked staple, not a powder, dumpling skin, bread or batter.
    // Keep the ingredient and leftover checks consistent with foodnet-staples.cjs.
    internal const string VermicelliPattern = "(?<!糯|玉|粘|黏|蓬萊|在來)米粉(?!糕|漿|糊|團|糰|餅|麵包)";
    internal static bool HasVermicelli(string text) => Regex.IsMatch(text, VermicelliPattern);
    internal static bool IsFlourLabel(string text) =>
        Regex.IsMatch(text, "^(?:糯|玉|粘|黏|蓬萊|在來)米粉(?:糕|漿|糊|團|糰|餅|麵包|湯)?$");
    private enum Group { Starch, Main, Egg, Side, Garnish, Broth, Fruit }
    private sealed record Ingredient(Group Group, FoodNutritionReference Reference, params string[] Aliases);
    private static readonly FoodNutritionReference FriedEgg = new("食藥署 K0150101 不加油煎蛋（纖維參考USDA 173423）", new(161, 13.5m, 4.9m, 11.3m, 145, 0));
    private static readonly FoodNutritionReference PlainWater = new("白開水", new(0, 0, 0, 0, 0, 0));
    private const decimal PancakeSkinGrams = 60m;
    private const decimal PancakeEggGrams = 52m;
    internal const decimal PancakeServingGrams = 117m;
    internal const decimal DrinkServingGrams = 240m;
    private const decimal PancakeTo100Grams = 100m / PancakeServingGrams;
    // HPA figures cover energy and macros. Sodium and fiber use the TFDA wrapper and egg entries.
    private static readonly FoodNutritionReference PlainPancake = new(
        "國健署原味蛋餅、食藥署 R2700301 蛋餅皮及 K0150101 煎蛋（鈉及纖維）",
        new(261 * PancakeTo100Grams, 11 * PancakeTo100Grams, 34 * PancakeTo100Grams, 9 * PancakeTo100Grams,
            (291 * PancakeSkinGrams + FriedEgg.Per100Grams.Sodium!.Value * PancakeEggGrams) / PancakeServingGrams,
            1.3m * PancakeSkinGrams / PancakeServingGrams));

    // References are per 100 g. The cooked reference can be an approximation of the actual cut or preparation.
    // Cooked, edible meat only. USDA SR Legacy, April 2018, per 100 g.
    // These are cut-specific proxies when a cooking method is not recorded.
    private static readonly Ingredient ChickenBreast = new(Group.Main,
        new("USDA FDC 171477 烤雞胸肉（不含皮）", new(165m,31.02m,0m,3.57m,74m,0m)), "雞胸肉","雞胸","烤雞胸肉");
    private static readonly Ingredient PorkRibs = new(Group.Main,
        new("USDA FDC 169178 烤豬肋排（可食部）", new(361m,20.89m,0m,30.86m,91m,0m)), "排骨","豬排骨","豬肋排","烤豬肋排","豬小排");

    // Look these up by whole food names: strawberry jam, fish-flavoured
    // snacks and imitation fish are not plain fruit or cooked fish.
    private static readonly Ingredient[] ExactComponents =
    [
        new(Group.Main, FoodNutritionReference.CookedFishIngredient, FoodNutritionReference.CookedFishIngredient.Names),
        new(Group.Main, FoodNutritionReference.DryCookedFish, FoodNutritionReference.DryCookedFish.Names),
        new(Group.Main, FoodNutritionReference.SteamedFish, FoodNutritionReference.SteamedFish.Names),
        new(Group.Broth, FoodNutritionReference.MisoSoup, FoodNutritionReference.MisoSoup.Names),
        new(Group.Fruit, FoodNutritionReference.Strawberry, FoodNutritionReference.Strawberry.Names),
        new(Group.Starch, FoodNutritionReference.Pancakes, FoodNutritionReference.Pancakes.Names),
        new(Group.Starch, FoodNutritionReference.Waffle, FoodNutritionReference.Waffle.Names)
    ];
    private static readonly Ingredient[] Ingredients =
    [
        new(Group.Starch, FoodNutritionReference.Find("白飯")!, "白飯", "白米", "米飯", "米粒", "熟飯"),
        new(Group.Starch, FoodNutritionReference.Find("糙米飯")!, "糙米", "糙米飯", "熟糙米"),
        new(Group.Starch, FoodNutritionReference.Find("米粉")!, "米粉", "熟米粉"),
        new(Group.Starch, FoodNutritionReference.Find("水餃")!, "水餃", "餃子", "水煮餃"),
        new(Group.Starch, FoodNutritionReference.Find("地瓜")!, "地瓜", "烤地瓜", "甘藷"),
        new(Group.Broth, FoodNutritionReference.Find("酸辣湯")!, "酸辣湯"),
        new(Group.Starch, new("食藥署 R2001301 冷凍烏龍麵", new(129, 3.4m, 28.2m, 0.3m, 192, 1.5m)), "麵", "麵條", "寬麵", "烏龍麵", "拉麵", "陽春麵", "細麵", "麵線"),
        new(Group.Main, new("食藥署 R4701201 嫩豆腐", new(53, 4.9m, 1.6m, 3, 32, .8m)), "嫩豆腐"),
        new(Group.Main, new("食藥署 R4700902 傳統豆腐", new(96, 9.6m, 1.9m, 5.5m, 7, 1.6m)), "豆腐", "板豆腐"),
        new(Group.Main, FoodNutritionReference.Find("豆乾")!, "豆乾", "小方豆乾", "豆干"),
        new(Group.Main, FoodNutritionReference.Find("鯖魚")!, "鯖魚", "烤鯖魚"),
        new(Group.Main, FoodNutritionReference.Find("秋刀魚")!, "秋刀魚", "烤秋刀魚"),
        new(Group.Main, FoodNutritionReference.Find("白蝦")!, "白蝦", "白對蝦", "白蝦肉", "鮮蝦", "大蝦", "蝦仁"),
        new(Group.Main, FoodNutritionReference.RawAnchovy, FoodNutritionReference.RawAnchovy.Names),
        new(Group.Main, FoodNutritionReference.CannedAnchovy, FoodNutritionReference.CannedAnchovy.Names),
        new(Group.Main, FoodNutritionReference.UnspecifiedAnchovy, FoodNutritionReference.UnspecifiedAnchovy.Names),
        new(Group.Main, FoodNutritionReference.Find("蛤蜊")!, "蛤蜊", "蛤仔", "文蛤"),
        new(Group.Side, FoodNutritionReference.Find("青花菜")!, "青花菜", "綠花椰菜"),
        new(Group.Side, FoodNutritionReference.Find("高麗菜")!, "高麗菜", "炒高麗菜", "甘藍"),
        new(Group.Side, FoodNutritionReference.Find("四季豆")!, "四季豆", "豆角", "菜豆"),
        new(Group.Side, FoodNutritionReference.Find("小番茄")!, "小番茄", "番茄", "聖女番茄"),
        new(Group.Side, FoodNutritionReference.Find("白蘿蔔")!, "白蘿蔔", "蘿蔔"),
        new(Group.Side, FoodNutritionReference.Find("冬瓜")!, "冬瓜"),
        new(Group.Side, new("食藥署 E6800101 絲瓜", new(19, 1.1m, 3.9m, 0.1m, 0, 1)), "絲瓜"),
        new(Group.Side, new("食藥署 G08001 香菇平均值", new(39, 3, 7.6m, 0.1m, 1, 3.8m)), "香菇", "菇類", "杏鮑菇", "雞腿菇", "菇"),
        new(Group.Side, new("食藥署 E7700701 綠豆芽", new(24, 2.3m, 4.1m, 0.2m, 16, 1.3m)), "豆芽菜", "綠豆芽", "豆芽"),
        new(Group.Side, new("USDA SR28 NDB 11118 大白菜泡菜", new(15, 1.1m, 2.4m, 0.5m, 498, 1.6m)), "泡菜", "韓式泡菜"),
        new(Group.Garnish, FoodNutritionReference.Find("蒜頭")!, "蒜頭", "大蒜", "蒜瓣"),
        new(Group.Egg, FoodNutritionReference.Find("滷蛋")!, "滷蛋", "雞滷蛋"),
        new(Group.Egg, FoodNutritionReference.Find("水煮蛋")!, "水煮蛋", "煮蛋", "水煮雞蛋", "溏心蛋", "糖心蛋", "水波蛋", "蛋花", "蒸蛋"),
        new(Group.Egg, FriedEgg, "煎蛋", "荷包蛋", "太陽蛋", "雞蛋", "炒蛋", "玉子燒", "半熟蛋", "溫泉蛋", "蛋"),
        new(Group.Main, new("食藥署 I0502101 櫻桃鴨胸肉片（纖維參考USDA 172408）", new(227, 16.7m, 4.7m, 17.2m, 37, 0)), "鴨肉", "鴨胸", "燒鴨", "烤鴨"),
        new(Group.Main, new("食藥署 I0504101 鴨腿（纖維參考USDA 172408）", new(282, 14.4m, 3.4m, 24.5m, 48, 0)), "鴨腿"),
        new(Group.Main, new("食藥署 R7300101 烤雞（纖維參考USDA 171450）", new(233, 22.8m, 3.6m, 14.2m, 195, 0)), "雞腿", "雞排", "雞肉", "雞胸", "禽肉", "炸雞", "烤雞"),
        new(Group.Main, FoodNutritionReference.Find("豬絞肉")!, "豬絞肉", "豬肉末", "碎豬肉"),
        new(Group.Main, new("食藥署 I0308201 帶皮五花肉參考成分（纖維參考USDA 167812）", new(368, 14.5m, 0, 33.9m, 62, 0)), "豬五花", "豬腩肉", "五花肉", "三層肉"),
        new(Group.Main, FoodNutritionReference.Find("牛絞肉")!, "牛絞肉", "絞牛肉", "牛肉末", "牛肉餅"),
        new(Group.Main, new("食藥署 I0304101 豬大里肌（纖維參考USDA 168230）", new(212, 19.2m, 0, 14.4m, 40, 0)), "豬肉", "排骨", "豬排", "滷肉", "紅燒肉", "控肉", "肉燥"),
        new(Group.Main, new("食藥署 I0110104 牛嫩肩里肌（纖維參考USDA 168654）", new(188, 20, 1.8m, 11.4m, 56, 0)), "牛肉", "牛腱", "牛腩", "牛排"),
        new(Group.Main, FoodNutritionReference.Find("鮭魚")!, "鮭魚"),
        new(Group.Side, new("食藥署 E3201203 青江菜", new(11, 1, 1.8m, 0.1m, 110, 1)), "青菜", "青江菜", "白菜", "菠菜", "菜心", "蔬菜"),
        new(Group.Side, new("食藥署 E0200101 胡蘿蔔", new(37, 1, 8.5m, 0.2m, 67, 2.7m)), "紅蘿蔔", "胡蘿蔔"),
        new(Group.Side, new("食藥署 E6400301 水果小胡瓜", new(11, 0.6m, 3, 0, 0, 1)), "小黃瓜", "小胡瓜"),
        new(Group.Side, new("食藥署 E53001 不結球萵苣平均值", new(13, 1.1m, 2.8m, 0.3m, 8, 1.6m)), "生菜", "蘿蔓", "萵苣"),
        new(Group.Side, new("食藥署 E7500201 紅甜椒", new(30, 0.8m, 7.1m, 0.5m, 1, 1.6m)), "甜椒", "紅椒", "彩椒"),
        new(Group.Side, new("USDA FoodData Central 169146 熟甜菜根", new(44, 1.68m, 9.96m, 0.18m, 77, 2)), "甜菜根"),
        new(Group.Garnish, new("USDA FoodData Central 172175 藍紋起司", new(353, 21.4m, 2.34m, 28.74m, 1146, 0)), "藍紋起司", "藍紋奶酪"),
        new(Group.Fruit, FoodNutritionReference.Find("蘋果")!, "蘋果"),
        new(Group.Fruit, FoodNutritionReference.Find("香蕉")!, "香蕉"),
        new(Group.Fruit, FoodNutritionReference.Find("芭樂")!, "芭樂"),
        new(Group.Fruit, FoodNutritionReference.Find("芒果")!, "芒果")
    ];

    private static readonly Ingredient Stock = new(Group.Broth,
        new("食藥署 P0500401 低脂高湯（纖維參考USDA 171538）", new(2, 0.3m, 0.3m, 0, 406, 0)), "高湯", "湯汁", "湯底");
    // Averaged densities of the cooked meat references, independent of the food label.
    private static readonly Ingredient UnspecifiedGroundMeat = new(Group.Main,
        new("USDA FoodData Central 174031 與 169192 熟絞肉平均值", new(253, 26.4m, 0.29m, 15.895m, 78.5m, 0)),
        "絞肉", "肉末", "碎肉");
    // The TFDA table leaves fat/fibre blank for regular soy sauce. Use the
    // corresponding light-coloured soy sauce cells for these two only. Keep
    // P0700101 sodium, since "light-coloured" does not mean reduced sodium.
    private static readonly FoodNutritionReference Seasoning = new("食藥署 P0700101 醬油調味當量（脂肪與纖維參考食藥署 P0700401）", new(90, 7.8m, 14.7m, 0.4m, 4997, 0.6m));
    private static readonly FoodNutritionReference CookingOil = new("食藥署 M1100101 大豆油用油當量（鈉與纖維參考USDA 171411）", new(884, 0, 0, 100, 0, 0));
    private static readonly FoodNutritionReference MapoSauce = new("食藥署 P1004601 麻婆醬", new(190, 2.9m, 23.1m, 9.5m, 1753, 2.6m));
    private static readonly Ingredient Scallion = new(Group.Garnish,
        new("食藥署 E23001 青蔥平均值", new(31, 1.3m, 6.6m, .2m, 1, 2.2m)), "青蔥", "蔥花", "蔥");

    public static MealEstimate? Estimate(string name, string? ingredients, decimal? weight) =>
        EstimateCore(name,ingredients,weight,false);

    // Only exact fresh names. A fruit word within a drink, preserve, dessert,
    // supplement or sauce must never silently pick a raw-ingredient reference.
    // Per 100 g edible portion, TFDA data.gov.tw/dataset/8543 and USDA SR Legacy.
    private static readonly Ingredient[] Fresh =
    [
        new(Group.Fruit,new("食藥署 D5000101 臺灣藍莓",new(53,.5m,13.6m,.3m,0,1.8m)),"藍莓"),
        new(Group.Fruit,new("食藥署 D11002 鳳梨平均值",new(53,.7m,13.6m,.1m,0,1.1m)),"鳳梨","鳳梨塊","鳳梨片"),
        new(Group.Fruit,new("食藥署 D19002 紅肉西瓜",new(33,.8m,8,.1m,1,.3m)),"西瓜","西瓜塊","西瓜片"),
        new(Group.Fruit,new("食藥署 D0500201 奇異果",new(56,1.1m,14,.3m,3,2.7m)),"奇異果","奇異果片"),
        new(Group.Fruit,new("食藥署 D02001 木瓜平均值",new(38,.6m,9.9m,.1m,3,1.4m)),"木瓜","木瓜塊"),
        new(Group.Fruit,new("食藥署 D20004 網紋洋香瓜",new(37,.9m,9.3m,0,13,.6m)),"甜瓜","哈密瓜","洋香瓜","香瓜","甜瓜塊","哈密瓜塊"),
        new(Group.Fruit,new("食藥署 D3600101 柳橙",new(44,.8m,11,.1m,5,2.1m)),"柳橙","柳丁","柳橙片"),
        new(Group.Fruit,new("USDA FoodData Central 174683 鮮葡萄",new(69,.72m,18.1m,.16m,2,.9m)),"葡萄","青葡萄","綠葡萄","紅葡萄","紫葡萄","黑葡萄"),
        new(Group.Fruit,new("USDA FoodData Central 167755 覆盆子",new(52,1.2m,11.94m,.65m,1,6.5m)),"覆盆子"),
        new(Group.Fruit,new("USDA FoodData Central 173946 黑莓",new(43,1.39m,9.61m,.49m,1,5.3m)),"黑莓"),
        new(Group.Fruit,new("USDA FoodData Central 169118 鮮梨",new(57,.36m,15.23m,.14m,1,3.1m)),"梨","梨子","青梨","西洋梨"),
        new(Group.Side,new("食藥署 E7100201 綠櫛瓜",new(13,2.2m,1.8m,0,0,.9m)),"櫛瓜","綠櫛瓜"),
        new(Group.Side,new("USDA FoodData Central 170383 球芽甘藍",new(43,3.38m,8.95m,.3m,25,3.8m)),"球芽甘藍","抱子甘藍"),
        new(Group.Side,new("USDA FoodData Central 171705 酪梨",new(160,2,8.53m,14.66m,7,6.7m)),"酪梨","酪梨片")
    ];

    // User-selected items for the interactive portion calculator. Do not let these
    // optional aliases reinterpret an existing food photo, import or dietary log.
    // TFDA 食品營養成分資料集 https://data.gov.tw/dataset/8543 — per 100 g edible part.
    private static readonly Ingredient[] Selections =
    [
        ..Fresh,
        new(Group.Main,new("USDA FoodData Central 168322 煎培根",new(468,33.92m,1.7m,35.09m,1684,0)),"煎培根"),
        new(Group.Fruit,new("食藥署 D3700401 黃皮葡萄柚",new(37,.7m,9.2m,.2m,4,1.1m)),"葡萄柚"),
        new(Group.Fruit,new("食藥署 D3400206 砂糖橘",new(50,.7m,12.6m,.3m,3,1.7m)),"橘子"),
        new(Group.Side,new("食藥署 G0100101 木耳",new(38,.9m,8.8m,.1m,12,7.4m)),"木耳","黑木耳"),
        new(Group.Side,new("食藥署 E2400101 白洋蔥",new(42,1,10,.1m,3,1.3m)),"洋蔥"),
        new(Group.Garnish,new("食藥署 C1705201 去膜花生仁（生）",new(558,28.8m,19.1m,45.4m,2,6.6m)),"花生","花生仁"),
        new(Group.Starch,new("食藥署 B0700201 馬鈴薯",new(77,2.6m,15.8m,.2m,3,1.3m)),"馬鈴薯","馬鈴薯片","馬鈴薯塊"),
        new(Group.Starch,new("食藥署 Q4200201 洋芋片",new(553,5.2m,55.8m,34.3m,383,2.2m)),"洋芋片"),
        new(Group.Starch,new("食藥署 A0400301 甜玉米",new(107,3.3m,17.8m,2.5m,2,4.7m)),"玉米","甜玉米"),
        new(Group.Starch,new("食藥署 Q1000101 土司",new(289,9.5m,48.6m,6.3m,443,3)),"吐司","土司"),
        new(Group.Garnish,new("食藥署 E23001 青蔥平均值",new(31,1.3m,6.6m,.2m,1,2.2m)),"青蔥","蔥花","蔥"),
        new(Group.Garnish,new("食藥署 E4000101 芫荽",new(26,2.3m,4.5m,.3m,17,3.2m)),"香菜","芫荽"),
        new(Group.Main,new("USDA FoodData Central 171638 以義式肉丸估算",new(286,14.4m,8.06m,22.21m,666,2.3m)),"肉丸","肉丸子"),
        new(Group.Broth,new("USDA FNDDS 2710488 紅茶茶湯",new(1,0,.3m,0,3,0)),"無糖紅茶"),
        new(Group.Broth,new("USDA FNDDS 2710490 綠茶茶湯",new(1,.22m,0,0,1,0)),"無糖綠茶"),
        new(Group.Broth,new("USDA FNDDS 2710375 黑咖啡",new(1,.12m,0,.02m,2,0)),"黑咖啡","無糖黑咖啡"),
        new(Group.Broth,FoodNutritionReference.OrangeJuice,"100%柳橙汁","柳橙汁"),
        new(Group.Broth,FoodNutritionReference.Find("無糖豆漿")!,"無糖豆漿"),
        new(Group.Broth,FoodNutritionReference.Find("豆漿")!,"豆漿"),
        new(Group.Broth,FoodNutritionReference.Find("全脂鮮乳")!,"牛奶","鮮乳","全脂鮮乳")
    ];

    private static Ingredient? SelectedItem(string label) =>
        Selections.FirstOrDefault(i=>i.Aliases.Contains(label,StringComparer.Ordinal)) ?? Match(label);

    // Additional cooked foods per 100 g edible portion. No substring matching:
    // a name such as 烤南瓜濃湯 or 紅辣椒油 is not a serving of the vegetable.
    private static readonly Ingredient[] Plated =
    [
        new(Group.Side, new("USDA SR Legacy 169296 烤冬南瓜（無鹽）", new(40,.9m,10.49m,.09m,4,3.2m)), "烤南瓜", "烤栗子南瓜"),
        new(Group.Starch, new("USDA SR Legacy 170033 烤馬鈴薯（不帶皮、無鹽）", new(93,1.96m,21.55m,.1m,5,1.5m)), "烤馬鈴薯"),
        new(Group.Starch, new("USDA SR Legacy 168483 烤甘藷（去皮、無鹽）", new(90,2.01m,20.71m,.15m,36,3.3m)), "烤地瓜","烤甘藷","烤甜薯"),
        new(Group.Starch, new("食藥署 Q1001101 餐包", new(365,7.2m,50.5m,14.9m,206,2)), "麵包卷","麵包捲","餐包"),
        new(Group.Side, new("食藥署 G2000101 洋菇", new(25,3,3.8m,.2m,19,1.3m)), "洋菇","蘑菇"),
        new(Group.Side, new("食藥署 E7500101 甜椒（青皮）", new(23,.8m,4.9m,.3m,4,2.1m)), "青椒"),
        new(Group.Garnish, new("USDA SR Legacy 170567 杏仁果（無調味）", new(579,21.15m,21.55m,49.93m,1,12.5m)), "杏仁","杏仁果"),
        new(Group.Main, new("USDA SR Legacy 174578 香腸（以熟豬肉香腸估算）", new(325,18.53m,1.42m,27.25m,814,0)), "香腸","煎香腸","烤香腸","炸香腸"),
        new(Group.Garnish, new("食藥署 E75006 紅辣椒平均值", new(80,3.6m,16.4m,.9m,6,11.4m)), "紅辣椒","辣椒")
    ];

    private static Ingredient? PlatedItem(string food, out bool extended)
    {
        extended = true;
        var label = HSN.FoodSafety.FoodLookupTerms.Canonical(food);
        if (label == "飯") return Match("白飯");
        if (label is "帶骨禽肉" or "帶骨雞腿")
        {
            extended = false;
            return Match("禽肉");
        }
        if (label == "培根") return SelectedItem("煎培根");

        static Ingredient? Exact(string value)
        {
            var match = SelectedItem(value);
            return match?.Aliases.Contains(value, StringComparer.Ordinal) == true ? match : null;
        }
        var simple = label.Length >= 3 && label[^1] is '塊' or '片' or '丁' or '段' or '條'
            ? label[..^1] : label;
        if (Plated.FirstOrDefault(p => p.Aliases.Contains(simple, StringComparer.Ordinal)) is { } special)
            return special;
        if (Exact(label) is { } exact)
        {
            extended = false;
            return exact;
        }
        if (simple != label && Exact(simple) is { Group: Group.Main or Group.Side or Group.Fruit } cut)
            return cut;
        // The reference is a proxy for the food, not an estimate of unobserved dressing.
        foreach (var prefix in new[] { "清炒","汆燙","清蒸","乾煎","香煎","煎","炒","烤","燙","蒸" })
            if (simple.StartsWith(prefix, StringComparison.Ordinal) &&
                Exact(simple[prefix.Length..]) is { Group: Group.Side or Group.Main } cooked)
                return cooked;
        return null;
    }

    // Resolve only a complete plate with a visible main. Leave composite dishes,
    // sauces, unknown meat and omitted ingredients on their existing path.
    internal static IReadOnlyList<LeftoverComposition.Food>? CookedPlate(string name, string? ingredients)
    {
        if (string.IsNullOrWhiteSpace(ingredients) || string.IsNullOrWhiteSpace(name) ||
            name.Contains("便當", StringComparison.Ordinal) || name.IndexOfAny(['湯','麵','羹','餅','汁','粥','飲','鍋','醬','堡']) >= 0)
            return null;
        var labels = Labels(ingredients);
        if (labels.Length is < 2 or > 12) return null;
        var rows = new List<(string Food, Ingredient Item)>();
        bool extended = false;
        foreach (var label in labels)
        {
            var item = PlatedItem(label, out var extra);
            if (item is null || item.Group == Group.Broth || item.Reference == FoodNutritionReference.UnspecifiedAnchovy ||
                rows.Any(r => r.Item.Reference == item.Reference)) return null;
            // A cooking prefix or cut suffix may already resolve to the same
            // food in the original mixture. Preserve that recipe's seasoning,
            // shares and rounding for all spellings of an identical plate.
            extended |= extra && Match(NormalizeIngredient(label, name))?.Reference != item.Reference;
            rows.Add((label,item));
        }
        // If a named species conflicts with a generic protein, don't
        // replace the older named-recipe decomposition with a generic one.
        if (labels.Contains("帶骨禽肉") && name.IndexOfAny(['鴨','牛','豬','羊','魚'])>=0) return null;
        if (!extended || rows.All(r => r.Item.Group != Group.Main) ||
            (name.Contains('飯') && rows.All(r => r.Item.Group != Group.Starch))) return null;
        var counts = rows.GroupBy(r=>r.Item.Group).ToDictionary(g=>g.Key,g=>g.Count());
        var total = counts.Keys.Sum(Share);
        return rows.Select(r => new LeftoverComposition.Food(r.Food,
            (decimal)Share(r.Item.Group) / total / counts[r.Item.Group], r.Item.Reference)).ToArray();
    }

    internal static MealEstimate? SinglePlate(string name, string? ingredients, decimal? weight)
    {
        if (weight is not (>0 and <=3000) || Labels(ingredients) is not [var food] || name != food)
            return null;
        var reference = food switch
        {
            "杏仁" or "杏仁果" or "煎香腸" or "烤香腸" or "炸香腸" => PlatedItem(food, out _)?.Reference,
            "煎豬絞肉" or "炒豬絞肉" => FoodNutritionReference.Find("豬絞肉"),
            "切塊西瓜" or "西瓜" => SelectedItem("西瓜")?.Reference,
            "玉米" or "煎培根" => SelectedItem(food)?.Reference,
            _ => null
        };
        return reference is null ? null : new(weight,reference.Estimate(weight),reference.Source);
    }

    internal static MealEstimate? FreshPlate(string name, string? ingredients, decimal? weight)
    {
        if (weight is not (>0 and <=3000)) return null;
        var labels = Labels(ingredients);
        if (labels.Length is <1 or >12) return null;
        var fruitPlate = name is "生鮮水果" or "水果" or "綜合水果" or "新鮮水果" or "水果拼盤" or "水果盤" or "水果切盤";
        if (!fruitPlate && !labels.Contains(name,StringComparer.Ordinal)) return null;
        var foods = new List<Ingredient>();
        foreach(var label in labels)
        {
            var item=SelectedItem(label);
            if(item is null || !item.Aliases.Contains(label,StringComparer.Ordinal)) return null;
            if (item.Group!=Group.Fruit && (fruitPlate || labels.Length>1 ||
                !(Fresh.Contains(item) || label is "紅蘿蔔" or "小黃瓜"))) return null;
            foods.Add(item);
        }
        // Use equal shares only for explicitly listed fresh fruits. The meal
        // weight is the original estimate. Never invent a standard serving.
        if(foods.Count==1)
            return new(weight,foods[0].Reference.Estimate(weight),foods[0].Reference.Source);
        var each=weight.Value / foods.Count;
        return new(weight,TotalNutrition(foods.Select(f=>f.Reference.Estimate(each)).ToList(),2,2),
            "整份重量依各項水果等分")
            {References=foods.Select(f=>f.Reference.Source).Distinct().ToArray()};
    }

    internal static MealEstimate? EstimateSelection(string name,string[] items,decimal weight)
    {
        if(items.Length==0||weight is <=0 or >3000)return null;
        // Adding unrelated sides does not identify a still-unresolved item.
        if (items.Any(x=>x.Normalize(System.Text.NormalizationForm.FormKC)
            is "肉類(種類未明)" or "飲品(種類未明)")) return null;
        if(items.Length==1)
        {
            var reference=SelectedItem(items[0])?.Reference??FindComponent(items[0]);
            return reference is null?null:new(weight,reference.Estimate(weight),reference.Source);
        }
        return EstimateCore(name,string.Join("、",items),weight,true);
    }

    internal static FoodNutritionReference? WholeServing(string name, string? ingredients) =>
        FoodNutritionReference.WholeServing(name, Labels(ingredients));

    // Share the serving plan with leftovers so that aliases, portions and
    // nutrition references cannot differ before and after the meal.
    internal static IReadOnlyList<LeftoverComposition.Food>? FruitPancakePlan(string title, string? ingredients)
    {
        if (title is not ("煎餅" or "鬆餅" or "水果煎餅" or "水果鬆餅")) return null;
        var list = Labels(ingredients);
        var baseName = list.FirstOrDefault(x => x is "鬆餅" or "煎餅");
        if (baseName is null) return null;
        var fruit = new List<(string Name, FoodNutritionReference Reference)>();
        foreach (var label in list.Where(x => x is not ("鬆餅" or "煎餅")))
        {
            if (Match(label) is not { Group: Group.Fruit } item ||
                !item.Aliases.Contains(label, StringComparer.Ordinal)) return null;
            if (!fruit.Any(f => f.Reference == item.Reference)) fruit.Add((label, item.Reference));
        }
        if (fruit.Count == 0) return null;
        decimal total = Share(Group.Starch) + Share(Group.Fruit);
        return [new(baseName, Share(Group.Starch) / total, FoodNutritionReference.Pancakes),
            .. fruit.Select(f => new LeftoverComposition.Food(f.Name, Share(Group.Fruit) / total / fruit.Count, f.Reference))];
    }

    private static MealEstimate? EstimateCore(string name, string? ingredients, decimal? weight, bool selections)
    {
        if (weight is not (> 0 and <= 3000)) return null;
        var labels = Labels(ingredients);
        if (!selections && WholeServing(name, ingredients) is { } whole)
            return new(weight, whole.Estimate(weight), whole.Source);
        if ((FruitPancakePlan(name, ingredients) ?? (selections ? null : CookedPlate(name, ingredients))) is { } plate)
        {
            var servings = plate.Select(item => item.Reference!.Estimate(weight * item.Share)).ToList();
            return new MealEstimate(weight, TotalNutrition(servings, 0, 1), "參考食材與份量比例")
            { References = plate.Select(s => s.Reference!.Source).ToArray() };
        }
        if (EstimateEggPancake(name, labels, weight.Value) is { } breakfast) return breakfast;
        if (LeftoverComposition.IsPreparedDish(name,ingredients))
        {
            // Use the identical prepared servings for the original estimate and the
            // later net-intake calculation. The full label list stays in safety checks.
            var servings = LeftoverComposition.Plan(new() { MealName=name, Ingredients=ingredients });
            if (servings.Count>0 && servings.All(item => item.Reference!=null))
            {
                var valuesByServing = servings.Select(item=>item.Reference!.Estimate(weight * item.Share)).ToList();
                return new MealEstimate(weight,TotalNutrition(valuesByServing,0,1),"依各份餐點及湯品估算")
                { References=servings.Select(s => s.Reference!.Source).Distinct().ToArray() };
            }
        }
        if (!selections && TryAdditionalPlate(name, ingredients, out var coveredParts))
        {
            if (coveredParts is null) return null;
            var valuesByPart = coveredParts.Select(p=>p.Reference!.Estimate(weight * p.Share)).ToList();
            return new MealEstimate(weight, TotalNutrition(valuesByPart,0,1), "參考食材與份量比例")
            { References = coveredParts.Select(p => p.Reference!.Source).Distinct().ToArray() };
        }
        // Use a moist-cooked reference for unspecified egg in soup. Keep the original ingredient label for the diary and leftovers.
        Ingredient? LookupItem(string food) => selections ? SelectedItem(food) : Match(food);
        var matched = labels.Select(label => LookupItem(label is "蛋" or "雞蛋" && name.EndsWith('湯')
            ? "水煮蛋" : NormalizeIngredient(label, name))).ToArray();
        var completeSelection = selections && matched.Length > 0 && matched.All(x => x is not null);
        var parts = matched.OfType<Ingredient>().Distinct().ToList();
        if (name.Contains("麻婆豆腐", StringComparison.Ordinal) && parts is [var tofu] &&
            tofu.Aliases.Any(alias => alias.EndsWith("豆腐", StringComparison.Ordinal)))
        {
            // Use a prepared sauce fraction in the absence of a measured recipe or identifiable additional protein.
            var sauceGrams = weight.Value * .12m;
            return new(weight, TotalNutrition([tofu.Reference.Estimate(weight.Value - sauceGrams),
                MapoSauce.Estimate(sauceGrams)], 0, 1), $"{tofu.Reference.Source}、{MapoSauce.Source}");
        }
        if (Match(name) is { Group: Group.Egg } egg && egg.Aliases.Contains(name, StringComparer.Ordinal) &&
            parts.Any(part => part.Group == Group.Egg) && parts.All(part => part.Group is Group.Egg or Group.Garnish) &&
            labels.All(label => Match(label) is not null || Scallion.Aliases.Contains(label, StringComparer.Ordinal)))
        {
            var herbs = parts.Where(part => part.Group == Group.Garnish).ToList();
            if (labels.Any(label => Scallion.Aliases.Contains(label, StringComparer.Ordinal))) herbs.Add(Scallion);
            var herbsGrams = herbs.Count == 0 ? 0m : weight.Value * .035m;
            var amounts = herbs.Select(part => part.Reference.Estimate(herbsGrams / herbs.Count)).ToList();
            amounts.Add(egg.Reference.Estimate(weight.Value - herbsGrams));
            return new(weight, TotalNutrition(amounts, 0, 1), "參考蛋及可見配料成分");
        }
        if ((name.Contains("沙拉", StringComparison.Ordinal) || name.Contains("配蔬菜", StringComparison.Ordinal)) &&
            parts.All(part => part.Group != Group.Main) && labels.Any(UnspecifiedGroundMeat.Aliases.Contains))
            parts.Add(UnspecifiedGroundMeat);
        var riceNoodle = HasVermicelli(name);
        var wheatNoodle = Regex.IsMatch(name, "(?<!炒)麵(?!粉|皮|筋|包|糊|衣|團|糰|茶|餅|龜)");
        var noodleMeal = riceNoodle || wheatNoodle;
        var riceMeal = name.Contains('飯') || name.Contains("便當", StringComparison.Ordinal);
        if (!parts.Any(part => part.Group == Group.Starch))
        {
            if (riceNoodle) parts.Add(Match("米粉")!);
            else if (wheatNoodle) parts.Add(Match("麵條")!);
            else if (name.Contains('飯')) parts.Add(Match("白飯")!);
        }
        if ((riceMeal || noodleMeal) && !parts.Any(part => part.Group == Group.Main) && Match(name) is { Group: Group.Main } main)
            parts.Add(main);

        // A serving of soup includes liquid even when recognition lists only its solid ingredients.
        if (name.EndsWith('湯') && parts.Any(part => part.Group == Group.Main)
            && !parts.Any(part => part.Group == Group.Broth)) parts.Add(Stock);
        if (parts.Count < 2 || parts.Count * 2 < labels.Length)
        {
            // An exact, complete fallback only on plates which would otherwise
            // require a model density. Do not silently replace an unlisted main
            // or a drink with the nutrient profile of several side dishes.
            if (selections || labels.Length < 2 || riceMeal || noodleMeal || name.EndsWith('湯')) return null;
            var covered = labels.Select(SelectedItem).ToArray();
            if (covered.Any(x => x is null) || !covered.Any(x => x!.Group == Group.Main)
                || covered.Any(x => x!.Group == Group.Broth)) return null;
            parts = covered.OfType<Ingredient>().Distinct().ToList();
            if (parts.Count < 2) return null;
        }
        // A photograph listing only vegetables may be missing its main dish. The visitor can
        // explicitly choose such a plate when every item resolves to a reference.
        if (!completeSelection && parts.All(part => part.Group is Group.Side or Group.Fruit or Group.Broth)
            && parts.Any(part => part.Group != Group.Fruit))
            return null;
        if (noodleMeal && !name.Contains("乾", StringComparison.Ordinal) &&
            (name.Contains("湯", StringComparison.Ordinal) || name.Contains("牛肉麵", StringComparison.Ordinal)) &&
            !parts.Any(part => part.Group == Group.Broth))
            parts.Add(Stock);

        var grouped = parts.GroupBy(part => part.Group).ToArray();
        var portions = grouped.Sum(group => Share(group.Key));
        // Survey foods already reflect typical cooking and seasoning.
        var addSeasoning = riceMeal && !name.Contains("原味", StringComparison.Ordinal) &&
            !parts.Any(p => p.Reference == FoodNutritionReference.DryCookedFish || p.Reference == FoodNutritionReference.SteamedFish);
        var cookingGrams = addSeasoning ? weight.Value * .012m : 0m;
        var seasoningGrams = addSeasoning ? weight.Value * .02m : 0m;
        var foodGrams = weight.Value - cookingGrams - seasoningGrams;
        var values = grouped.SelectMany(group => group.Select(part =>
            part.Reference.Estimate(foodGrams * Share(group.Key) / portions / group.Count()))).ToList();
        if (cookingGrams > 0) values.Add(CookingOil.Estimate(cookingGrams));
        if (seasoningGrams > 0) values.Add(Seasoning.Estimate(seasoningGrams));

        var note = parts.Any(part => part.Reference == FoodNutritionReference.UnspecifiedAnchovy)
            ? MealNutritionEstimator.UncertainAnchovySodiumNote : null;
        var sources = parts.Select(p => p.Reference.Source).Distinct().ToList();
        if (cookingGrams > 0) sources.Add(CookingOil.Source);
        if (seasoningGrams > 0) sources.Add(Seasoning.Source);
        return new MealEstimate(weight, TotalNutrition(values, 0, 1), "參考食材與份量比例", note)
        { References = sources.ToArray() };
    }

    internal static (string Name, string? Ingredients) OmitPredictedAnchovyPreparation(string name, string? ingredients)
    {
        static bool IsSpecific(string label) => FoodNutritionReference.Find(label) is { } reference &&
            (reference == FoodNutritionReference.RawAnchovy || reference == FoodNutritionReference.CannedAnchovy);

        var labels = Labels(ingredients);
        if (labels.Any(IsSpecific))
            ingredients = string.Join('、', labels.Select(label => IsSpecific(label) ? "鯷魚" : label));
        return (IsSpecific(name) ? "鯷魚" : name, ingredients);
    }

    internal static bool HasUnspecifiedAnchovy(string name, string? ingredients)
    {
        var nameReference = FoodNutritionReference.Find(name);
        if (nameReference == FoodNutritionReference.UnspecifiedAnchovy) return true;
        var parts = Labels(ingredients).Select(FoodNutritionReference.Find).ToArray();
        if (parts.Contains(FoodNutritionReference.UnspecifiedAnchovy)) return true;
        return name.Contains("鯷魚", StringComparison.Ordinal) &&
            nameReference != FoodNutritionReference.RawAnchovy && nameReference != FoodNutritionReference.CannedAnchovy &&
            !parts.Contains(FoodNutritionReference.RawAnchovy) && !parts.Contains(FoodNutritionReference.CannedAnchovy);
    }

    private static MealEstimate? EstimateEggPancake(string name, string[] labels, decimal weight)
    {
        var nameParts = name.Normalize(NormalizationForm.FormKC).Split(["+", "/", "、", "搭配", "與"],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (nameParts.Length is < 1 or > 2 || !IsPlainPancake(nameParts[0])) return null;

        var extraFoods = nameParts.Skip(1).Concat(labels.Select(label => label.Normalize(NormalizationForm.FormKC)))
            .Where(label => !IsPlainPancake(label) && label is not ("蛋餅皮" or "餅皮" or "麵皮" or "蛋" or "雞蛋" or "煎蛋" or "青蔥" or "蔥花" or "蔥"));
        FoodNutritionReference? drink = null;
        var hasDrink = false;
        foreach (var label in extraFoods)
        {
            hasDrink = true;
            if (label is "飲品" or "飲料" or "飲品(種類未明)" or "飲料(種類未明)") continue;
            var reference = label switch
            {
                "豆漿" or "無糖豆漿" or "豆漿(無糖)" or "全脂鮮乳" => FoodNutritionReference.Find(label),
                "水" or "白開水" or "開水" => PlainWater,
                _ => null
            };
            if (reference is null || (drink is not null && drink != reference)) return null;
            drink = reference;
        }

        // A 240 mL cup at about 1 g/mL supplies the reference drink share of a combined meal.
        var scale = weight / (PancakeServingGrams + (hasDrink ? DrinkServingGrams : 0m));
        var values = new List<NutritionValues> { PlainPancake.Estimate(PancakeServingGrams * scale) };
        if (drink is not null) values.Add(drink.Estimate(DrinkServingGrams * scale));
        var source = PlainPancake.Source;
        if (drink is not null) source += $"、{drink.Source}";
        return new(weight, TotalNutrition(values, 2, 2), source,
            hasDrink && drink is null ? MealNutritionEstimator.UnidentifiedPancakeDrinkNote : null);
    }

    private static bool IsPlainPancake(string name) => name is "蛋餅" or "原味蛋餅" or "蔥花蛋餅" or "青蔥蛋餅";

    internal static FoodNutritionReference? FindComponent(string label) =>
        IsPlainPancake(label) ? PlainPancake
        : label is "水" or "開水" or "白開水" ? PlainWater
        : FoodNutritionReference.Find(label) ?? Match(label)?.Reference
        ?? Selections.FirstOrDefault(item=>item.Aliases.Contains(label,StringComparer.Ordinal))?.Reference;

    internal static bool HasSeparateFoods(string name, string? ingredients)
    {
        var labels = Labels(ingredients);
        var reference = FoodNutritionReference.Find(name);
        if (reference == FoodNutritionReference.OrangeJuice || reference == FoodNutritionReference.OrangeDrink)
            return labels.Any(label => label is not ("柳橙" or "柳丁" or "甜橙") && FoodNutritionReference.Find(label) != reference);
        if (ExactComponents.Any(part => part.Reference == reference))
            return labels.Any(label => FoodNutritionReference.Find(label) != reference && Match(label)?.Group != Group.Garnish);
        var parts = labels.Select(Match).OfType<Ingredient>().ToArray();
        if (LeftoverComposition.IsPreparedDish(name,ingredients))
            return LeftoverComposition.Plan(new() { MealName=name, Ingredients=ingredients }).Count>1;
        if (Match(name) is not { } namedFood || namedFood.Group is Group.Garnish or Group.Broth) return false;
        return parts
            .Any(part => part.Reference != namedFood.Reference && part.Group != Group.Garnish);
    }

    private static string[] Labels(string? ingredients) => (ingredients ?? "").Split(
            ['、', '，', ',', '；', ';', '\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.Ordinal).Take(16).ToArray();

    internal static string NormalizeIngredient(string label, string title)
    {
        if (label != "帶骨禽肉") return HSN.FoodSafety.FoodLookupTerms.Canonical(label);
        if (title.Contains("牛肉麵", StringComparison.Ordinal)) return "牛肉";
        return title.Contains('鴨') ? "鴨肉" : label;
    }

    private static NutritionValues TotalNutrition(List<NutritionValues> values, int energySodiumDigits, int gramDigits)
    {
        return new NutritionValues
        {
            CaloriesKcal = Total(value => value.CaloriesKcal, energySodiumDigits),
            ProteinG = Total(value => value.ProteinG, gramDigits),
            CarbsG = Total(value => value.CarbsG, gramDigits),
            FatG = Total(value => value.FatG, gramDigits),
            SodiumMg = Total(value => value.SodiumMg, energySodiumDigits),
            FiberG = Total(value => value.FiberG, gramDigits)
        };

        decimal? Total(Func<NutritionValues, decimal?> read, int precision)
        {
            var amounts = values.Select(read).ToArray();
            return amounts.All(amount => amount.HasValue)
                ? Math.Round(amounts.Sum()!.Value, precision, MidpointRounding.AwayFromZero)
                : null;
        }
    }

    // Exact labels win. If a preparation prefix makes the label longer,
    // nested names such as 紅蘿蔔 must take precedence over the alias 蘿蔔.
    // Preserve the original precedence between unrelated foods in a dish title.
    private static Ingredient? Match(string label)
    {
        label = HSN.FoodSafety.FoodLookupTerms.Canonical(label);
        if (ExactComponents.FirstOrDefault(p => p.Aliases.Contains(label, StringComparer.Ordinal)) is { } exact) return exact;
        if (Stock.Aliases.Contains(label, StringComparer.Ordinal)) return Stock;
        if (ChickenBreast.Aliases.Contains(label, StringComparer.Ordinal)) return ChickenBreast;
        if (PorkRibs.Aliases.Contains(label, StringComparer.Ordinal)) return PorkRibs;
        Ingredient? match = null;
        string? key = null;
        foreach (var part in Ingredients)
        foreach (var alias in part.Aliases)
        {
            if (alias == label) return part;
            if (part.Group == Group.Starch || part.Reference == FoodNutritionReference.UnspecifiedAnchovy ||
                alias.Length < 2 || !label.Contains(alias, StringComparison.Ordinal)) continue;
            if (key is null || (alias.Length > key.Length && alias.Contains(key, StringComparison.Ordinal)))
            {
                match = part;
                key = alias;
            }
        }
        return match;
    }

    private static int Share(Group group) => group switch
    {
        Group.Starch => 45, Group.Main => 35, Group.Egg => 14,
        Group.Side => 26, Group.Garnish => 7, Group.Broth => 40, Group.Fruit => 22,
        _ => 0
    };
}
