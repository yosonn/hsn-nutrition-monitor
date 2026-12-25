using System.Text.Json;
using API_HSN_DDM.Contracts;
using HSN.FoodSafety;
using static API_HSN_DDM.Services.LocalMealReport;

namespace API_HSN_DDM.Services;

internal static class LocalHealthyRecipes
{
    private const string PlateGuide = "https://www.hpa.gov.tw/3821/ebc";
    private static readonly HashSet<string> PlantFoods = new(StringComparer.Ordinal)
    {
        "白飯", "糙米飯", "糙米", "米飯", "白米", "麵條", "冬粉", "米粉", "板豆腐", "嫩豆腐", "豆腐", "豆乾",
        "香菇", "高麗菜", "小白菜", "青江菜", "大白菜", "大黃瓜", "小黃瓜", "冬瓜", "紅蘿蔔", "白蘿蔔",
        "南瓜", "地瓜", "玉米", "青蔥", "菠菜", "青花菜", "花椰菜", "四季豆", "茄子", "洋蔥", "番茄", "蘋果", "芭樂", "無糖豆漿"
    };
    private static readonly HashSet<string> SupportedRestrictions = new(StringComparer.Ordinal)
    {
        "不吃內臟", "不吃牛肉", "不吃豬肉", "不吃生食", "全素（純植物性）", "蛋奶素", "乳糖不耐",
        "低脂飲食", "低鈉飲食", "高纖飲食"
    };

    // These are serving ideas, never a prescribed portion. The same checked card goes
    // to the local view, the anonymous experience, and the optional ordering workflow.
    private sealed record Recipe(string Name, string[] Ingredients, bool PlantBased, bool LightMeal,
        string Cook, string Order, string Shop)
    {
        public RecipeCard Card(string source) => new(Name, Ingredients,
            (source switch { "eat_out" => Order, "convenience_store" => Shop, _ => Cook })
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static readonly Recipe[] Recipes =
    [
        new("雞肉高麗菜飯", ["白飯", "雞胸肉", "高麗菜", "紅蘿蔔"], false, false,
            "雞胸肉逆紋切片，高麗菜撕成小片，紅蘿蔔切薄片。|紅蘿蔔先下鍋，加少許水燜軟，再鋪上雞肉與高麗菜。|雞肉熟透後，連同蔬菜和少量菜汁一起鋪在熱飯上。",
            "到自助餐點白飯和清蒸雞胸，配高麗菜與炒紅蘿蔔。|請店家保留雞肉原味，飯上不淋滷汁，兩樣菜分開夾。|也能選同樣配菜的去皮雞肉便當，醬包另放。",
            "選一包原味熟雞胸、一份白飯和含高麗菜、紅蘿蔔的熟蔬菜。|依包裝指示分別加熱，把雞胸撕成細條鋪在飯上。|先用蔬菜拌飯，再決定是否需要調味包。"),
        new("香菇豆腐飯", ["白飯", "板豆腐", "香菇", "高麗菜"], true, false,
            "板豆腐擦乾切厚片，香菇切片，高麗菜切寬條。|先乾煎豆腐至兩面微黃，移到鍋邊，放入香菇煸香。|加入高麗菜和少量水燜至熟軟，連同豆腐盛在白飯上。",
            "在自助餐選一份香菇燴豆腐，搭配清炒高麗菜與白飯。|若店家只有分開的菜色，單點原味板豆腐及炒香菇一起配飯。|選清炒或蒸的做法，燴汁與飯分開裝。",
            "找原味白飯、即食板豆腐及香菇高麗菜熟食。|依各自標示加熱或開封，將豆腐切小塊放在飯上。|把熟蔬菜疊在豆腐上，用香菇的香味拌飯。"),
        new("鮭魚花椰菜飯", ["白飯", "鮭魚", "花椰菜"], false, false,
            "花椰菜分成小朵，魚排擦乾，檢查並挑除魚刺。|將鮭魚烤至中心熟透，另鍋蒸熟花椰菜。|把鮭魚剝成大塊配白飯，花椰菜排在旁邊。",
            "到定食店點烤鮭魚、白飯和燙花椰菜。|選原味烤魚，請店家把醬分開，配菜優先選清燙的花椰菜。|先挑掉細刺，再把魚肉剝開配飯。",
            "找熟鮭魚白飯餐盒，再搭一份加熱花椰菜。|將餐盒與蔬菜依標示加熱，分開取用醬包。|若是調味魚排，先比較不同餐盒的每份鈉含量。"),
        new("番茄炒蛋燴飯", ["白飯", "番茄", "雞蛋", "青蔥"], false, false,
            "番茄切小塊，青蔥切末，雞蛋打散。|蛋液入鍋炒至凝固取出，番茄下鍋炒出汁。|雞蛋回鍋加蔥末拌至全熟，把番茄汁和蛋一起盛在熱飯上。",
            "去自助餐選番茄炒蛋和白飯，請店家撒少許蔥花。|選番茄塊多、蛋煮熟的那盤，只取少量燴汁拌飯。|想保留口感可將飯和菜分開打包。",
            "選白飯、全熟蛋與番茄蔥花熟食。|將熟蛋切小塊，和加熱的番茄拌勻。|把番茄蛋鋪在飯上，用番茄汁拌飯。"),
        new("南瓜香菇炊飯", ["白飯", "南瓜", "香菇", "高麗菜"], true, false,
            "南瓜切小丁，香菇切片，高麗菜切絲。|將南瓜蒸軟，另鍋把香菇炒香，加高麗菜燜熟。|拌入熱飯與南瓜丁，保留部分南瓜塊增加口感。",
            "找有南瓜飯的蔬食餐館，搭配炒香菇和高麗菜。|若店裡供應白飯，可另外夾蒸南瓜，壓成小塊和飯一起吃。|選原味熟蔬菜，讓南瓜和菇類的甜味更明顯。",
            "選白飯、熟南瓜與香菇高麗菜。|每樣依標示加熱，趁熱壓碎一部分南瓜拌進飯裡。|最後放上熟香菇、高麗菜和剩餘的南瓜。"),
        new("高麗菜炒米粉", ["米粉", "高麗菜", "紅蘿蔔", "香菇"], true, false,
            "依包裝指示將米粉泡軟瀝乾。高麗菜、紅蘿蔔、香菇切絲。|香菇下鍋煸香，加入紅蘿蔔和高麗菜炒軟。|加入米粉和少量水翻拌至熟，用筷子撥鬆盛盤。",
            "到小吃店點蔬食炒米粉，選高麗菜、紅蘿蔔和香菇絲。|點餐時指定清炒，不加額外的配料或澆頭。|若可單點高麗菜，把菜拌進米粉裡一起吃。",
            "找包裝標示有高麗菜、紅蘿蔔和香菇的蔬食炒米粉。|加熱後先撥鬆米粉，將底部蔬菜拌開。|另附的醬包可以分開使用。"),
        new("雞絲青江菜湯麵", ["麵條", "雞胸肉", "青江菜", "青蔥"], false, false,
            "雞胸肉煮至全熟，稍涼後順紋撕成雞絲。|麵條煮熟，青江菜洗淨切段下鍋燙熟。|碗中放麵、雞絲和青菜，倒入煮滾的湯，撒上蔥花。",
            "到麵店點雞絲清湯麵，加一份燙青江菜和蔥花。|請店家不加額外的油蔥，把雞絲鋪在麵上。|想少喝湯可改點湯、麵分裝。",
            "選配有青江菜及蔥花的清湯麵，搭原味熟雞胸。|依標示加熱，將熟雞胸撕成細絲放上麵。|若有調味包，先用少量拌開。"),
        new("洋蔥鮮菇蒸地瓜", ["地瓜", "洋蔥", "香菇", "小白菜"], true, false,
            "地瓜洗淨切塊蒸軟，洋蔥、香菇切片。|將洋蔥炒至透明，放入香菇與小白菜，蓋鍋燜熟。|把熟地瓜對切，鋪上洋蔥鮮菇，配小白菜食用。",
            "選烤地瓜搭洋蔥炒香菇，再加一份燙小白菜。|請店家把熟菜單獨裝，地瓜剝開再夾入香菇。|用洋蔥本身的甜味調味。",
            "取一條烤地瓜，搭配有洋蔥、香菇和小白菜的熟蔬菜。|蔬菜依標示加熱，地瓜從中間剖開。|把洋蔥和菇類夾進地瓜，小白菜另外搭配。"),
        new("烤地瓜配無糖豆漿", ["地瓜", "無糖豆漿"], true, true,
            "挑粗細均勻的地瓜，刷洗表皮，擦乾水分。|整條放進烤箱，烤到筷子能穿過最厚的地方。|稍涼後剝開地瓜，搭配一杯無糖豆漿。",
            "在早餐店點原味烤地瓜，搭一杯無糖豆漿。|選整條烤熟的地瓜，保留原味，不加糖漿。|趕時間可請店家將地瓜對切，和豆漿分開外帶。",
            "從烤地瓜櫃挑一條中段已軟、表皮完整的原味地瓜。|到冷藏櫃挑無糖豆漿，比較每瓶含幾份。|把地瓜剝開分塊，搭豆漿一起吃，剩餘飲品依包裝指示冷藏。"),
        new("南瓜豆腐粥", ["白飯", "南瓜", "板豆腐"], true, true,
            "南瓜去籽切丁，板豆腐切成小方塊。|白飯加水和南瓜煮到鬆軟，用湯匙壓碎部分南瓜。|加入豆腐繼續煮至熱透，輕輕攪勻盛碗。",
            "在清粥店點白粥、蒸南瓜和原味豆腐。|先將南瓜壓入熱粥，保留幾塊增加口感。|將豆腐分成小塊拌入，省去額外的醬汁。",
            "選原味白粥、熟南瓜和即食板豆腐。|依包裝指示分別加熱，將南瓜壓成泥拌進熱粥。|把豆腐切成小丁，最後才加入，讓豆腐保留形狀。"),
        new("高麗菜煎蛋飯糰", ["白飯", "雞蛋", "高麗菜"], false, true,
            "高麗菜切絲炒熟、瀝乾，雞蛋打散煎至全熟。|將白飯鋪在乾淨的飯糰模具內，放入高麗菜和蛋片。|覆上另一層飯輕壓成形，現做現吃。",
            "到飯糰攤選白飯，搭配全熟煎蛋和炒高麗菜。|請店家把高麗菜瀝乾，餡料只留這兩樣。|請店家捲緊對切，趁熱吃，米飯較不易被菜汁浸軟。",
            "選原味白飯、全熟蛋和熟高麗菜。|依標示加熱白飯和高麗菜，把熟蛋切碎，高麗菜瀝乾。|用保鮮膜攤平米飯，包入蛋和菜，收口捏成飯糰。"),
        new("南瓜雞肉粥", ["白飯", "南瓜", "高麗菜", "雞胸肉"], false, true,
            "雞胸肉和南瓜切小丁，高麗菜切細絲。|白飯加水和南瓜煮至軟爛，再加雞肉和高麗菜。|煮至雞肉完全熟透，趁熱盛碗。",
            "到粥店選白粥底的雞肉粥。|請店家加入南瓜丁和高麗菜絲，用南瓜的甜味帶出粥香。|若店裡供應的是蒸南瓜，可另外點一份，壓碎後拌入熱粥。",
            "選原味粥、熟雞胸、熟南瓜與高麗菜。|將各項依標示加熱，把熟雞胸撕小片，南瓜略壓成泥。|先把南瓜拌進粥裡，再加入雞絲和切小段的高麗菜。"),
        new("玉米香菇蔬菜粥", ["白飯", "玉米", "高麗菜", "香菇"], true, true,
            "香菇切薄片，高麗菜切絲，玉米取粒。|白飯加水煮開，放入香菇、玉米和高麗菜。|小火煮到粥稠、配料熟軟，盛碗前拌勻。",
            "在蔬食粥店點玉米香菇粥，請店家加高麗菜絲。|選白粥底，保留香菇片與整粒玉米的口感。|若蔬菜另外供應，先瀝去菜汁再拌進熱粥。",
            "拿一份原味粥，搭配熟玉米粒與香菇高麗菜。|各自依標示加熱，先將熟玉米和粥拌勻。|把高麗菜與香菇切小段，放進粥裡略燜再吃。"),
        new("蒸地瓜佐南瓜泥", ["地瓜", "南瓜"], true, true,
            "將地瓜、南瓜洗淨，南瓜去籽，切成大小相近的塊狀。|分開蒸至筷子可穿透，將南瓜趁熱壓成泥。|把地瓜對切，塗上南瓜泥，再放幾塊南瓜增加口感。",
            "在自助餐選蒸地瓜和原味蒸南瓜。|挑已蒸軟的南瓜，用湯匙壓成泥。|地瓜切成一口大小，蘸著南瓜泥吃，或將兩種切塊交錯擺盤。",
            "選原味烤地瓜與熟南瓜塊。|依標示加熱南瓜，將一半壓成粗泥，留另一半切丁。|沿長邊剖開地瓜，抹上南瓜泥，再撒上南瓜丁。")
    ];

    public static NutritionWorkflowResult Build(NutritionWorkflowRequest request) => BuildSet(request, 3);

    // Browsing all matching dishes is optional. Keep desktop/Dify ranking at three choices.
    internal static NutritionWorkflowResult Browse(NutritionWorkflowRequest request) => BuildSet(request, Recipes.Length);

    private static NutritionWorkflowResult BuildSet(NutritionWorkflowRequest request, int limit)
    {
        using var context = JsonDocument.Parse(request.ContextJson);
        var profile = context.RootElement;
        var diseases = Labels(profile, "diseases").ToArray();
        var allergens = Labels(profile, "allergens").ToArray();
        var restrictions = Labels(profile, "restrictions").ToArray();
        var kidney = diseases.Any(IsKidneyCondition);
        var supplied = Labels(profile, "care_plan_foods").ToArray();
        var vegan = restrictions.Contains("全素（純植物性）");
        var vegetarian = restrictions.Contains("蛋奶素");
        var blocked = allergens.Concat(restrictions).ToArray();
        bool CanUse(string food) => !blocked.Any(label => Matches(label, food))
            && !FoodSafetyMatcher.RecipeHasConflict(request.ExcludedFoodTerms, [food])
            && (PlantFoods.Contains(food) || (!vegan && (!vegetarian || food is "雞蛋" or "牛奶" or "優格" or "起司")));
        var mode = request.MealSource switch { "eat_out" => "外食", "convenience_store" => "便利商店", _ => "自煮" };
        var title = $"{request.MealType} · {mode}";
        var lightMeal = request.MealType is "早餐" or "點心" or "宵夜";
        var specialDiet = restrictions.Any(value => !SupportedRestrictions.Contains(value));
        var choices = Recipes.Where(r => r.LightMeal == lightMeal && (!vegan || r.PlantBased)
                && r.Ingredients.All(CanUse))
            .Select(r => r.Card(request.MealSource))
            .Where(c => !FoodSafetyMatcher.RecipeHasConflict(request.ExcludedFoodTerms, c.Ingredients.Prepend(c.Title).Concat(c.Steps)))
            .OrderBy(c => Priority(c.Title, request.MealType, request.MealSource))
            .ToArray();

        if (kidney || supplied.Length > 0 || specialDiet)
        {
            var foods = supplied.Where(CanUse).Where(f => f.Length <= 36 && f == Plain(f))
                .Distinct(StringComparer.Ordinal).Take(8).ToArray();
            var note = kidney
                ? "請沿用照護團隊訂定的份量及鉀、磷、鈉與蛋白質目標。"
                : "食材及份量沿用你已確認的飲食計畫。";
            if (supplied.Length > foods.Length) note += "已排除與飲食條件衝突或無法比對的食材。";
            if (foods.Length == 0)
            {
                // Never use an empty/fully rejected care plan as permission to recommend a dish.
                // Teaching examples have no approved ingredient list and cannot enter Dify ranking.
                var examples = kidney && !specialDiet && supplied.Length == 0
                    ? choices.Where(c => !FoodSafetyMatcher.Check(request.RecipeNoticeRules, c.Ingredients).Any()).Take(2).ToArray()
                    : [];
                return Result(title + " · 備餐示例", Examples(request.MealSource, examples),
                    "尚未選定可用食材。以下僅示範備餐方法，不代表適合你的飲食計畫。" + note, kidney ? KidneySource : PlateGuide);
            }
            return Result(title, PlanCards(request.MealSource, foods, choices), note, kidney ? KidneySource : PlateGuide);
        }

        var cards = choices.Take(limit).ToArray();
        if (cards.Length == 0)
            return Result(title, Examples(request.MealSource, []), "沒有符合目前飲食條件的搭配。請選擇已確認的食材。", PlateGuide);
        var notes = new List<string>();
        var dailySodium = Number(Property(profile, "actuals"), "Sodium");
        if (dailySodium is { } amount && request.TargetSodiumMg is > 0 && amount >= request.TargetSodiumMg)
            notes.Add($"今天記錄的鈉為 {amount:0.##} mg，已達你設定的上限。可比對這餐的每份鈉含量。");
        if (allergens.Length > 0)
            notes.Add("已篩選食材，外食仍需留意過敏原與交叉接觸。");
        if (request.MealSource == "convenience_store") notes.Add("依店內品項搭配，組合餐的成分以包裝標示為準。");
        return Result(title, cards, string.Join(" ", notes), PlateGuide);
    }

    private static int Priority(string dish, string meal, string source) => (meal, source, dish) switch
    {
        ("宵夜", _, "南瓜豆腐粥") or ("點心", _, "蒸地瓜佐南瓜泥") or ("早餐", "eat_out", "高麗菜煎蛋飯糰") => 0,
        ("午餐", _, "高麗菜炒米粉") or ("午餐", _, "雞絲青江菜湯麵") => 1,
        ("晚餐", "eat_out", "番茄炒蛋燴飯") or ("晚餐", "eat_out", "雞肉高麗菜飯") => 1,
        ("晚餐", "eat_out", "香菇豆腐飯") => 2,
        (_, "convenience_store", "雞肉高麗菜飯" or "鮭魚花椰菜飯" or "烤地瓜配無糖豆漿") => 1,
        (_, _, "香菇豆腐飯" or "雞肉高麗菜飯") => 3,
        _ => 4
    };

    internal static NutritionWorkflowResult? WithOrder(NutritionWorkflowResult local, IReadOnlyList<string> titles)
    {
        var allowed = local.RecipeCards.ToDictionary(card => card.Title, StringComparer.Ordinal);
        if (titles.Count != allowed.Count || titles.Distinct(StringComparer.Ordinal).Count() != allowed.Count
            || titles.Any(title => !allowed.ContainsKey(title))) return null;
        var ordered = titles.Select(title => allowed[title]).ToArray();
        return Result(local.SummaryText ?? "", ordered, local.RecipeNote ?? "",
            local.Citations[0].GetProperty("url").GetString()!);
    }

    private static RecipeCard[] Examples(string source, RecipeCard[] examples)
    {
        if (examples.Length == 0)
            return [new("先選擇已確認的食材", [], ["從上方勾選可用食材，或直接輸入你的清單。", "再按「找餐點搭配」依照清單組合菜色。"])];
        return examples.Select((item, index) =>
        {
            var heading = source == "self_cook" && index == 0 ? "清蒸便當" : item.Title;
            var method = source switch
            {
                "eat_out" => $"點餐時可把「{item.Title}」拆成單點品項，逐項對照可用食材。",
                "convenience_store" => $"用「{item.Title}」練習看配料表，逐一核對成分和每份標示。",
                _ when index == 0 => $"以「{item.Title}」為例，將可蒸煮的配菜分開備料、分格裝盒。",
                _ => $"以「{item.Title}」為例，把主食和配菜分開準備，方便按計畫取量。"
            };
            return new RecipeCard(heading, [], [$"菜色拆解　{string.Join("、", item.Ingredients)}", method]);
        }).ToArray();
    }

    private static RecipeCard[] PlanCards(string source, string[] foods, RecipeCard[] choices)
    {
        var cards = choices.Where(c => c.Ingredients.All(f => foods.Contains(f, StringComparer.Ordinal)))
            .Take(2).ToList();
        // A free-form list may contain a drink, fruit, or an unfamiliar packaged item.
        // Only attach a cooking method to ingredients for which we know the preparation.
        var grain = foods.Where(f => f is "白飯" or "糙米飯" or "米飯" or "地瓜" or "米粉" or "麵條").ToArray();
        var meat = foods.Where(f => f is "雞胸肉" or "雞腿肉" or "豬里肌" or "鮭魚" or "雞蛋" or "板豆腐" or "嫩豆腐" or "豆腐").ToArray();
        var veg = foods.Except(grain).Except(meat).Where(f => PlantFoods.Contains(f)
            && f is not ("芭樂" or "蘋果" or "無糖豆漿" or "白米" or "糙米" or "冬粉")).ToArray();
        var items = meat.Concat(veg).Concat(grain).ToArray();
        var description = string.Join("、", foods.Take(3)) + (foods.Length > 3 ? "等" : "");
        var shortName = string.Join("佐", items.Take(2));
        if (string.IsNullOrWhiteSpace(shortName)) shortName = Plain(foods[0]);
        var main = grain.FirstOrDefault();
        var title = main != null && !shortName.Contains(main, StringComparison.Ordinal) ? shortName + "配" + main : shortName;
        string Join(string[] parts) => string.Join("、", parts);
        var steps = new List<string>();
        if (source == "eat_out")
        {
            steps.Add($"單點{description}，請店家把配料與醬汁分開。");
            if (meat.Length > 0) steps.Add($"請將{Join(meat)}完全煮熟，原味上桌。");
            if (veg.Length > 0) steps.Add($"另點清燙或蒸熟的{Join(veg)}，避免額外澆汁。");
            steps.Add("比對餐點內容後，依計畫分裝每一項的份量。");
        }
        else if (source == "convenience_store")
        {
            steps.Add($"找成分單純的{description}，逐一比對品名與配料表。");
            steps.Add("先確認一包有幾份，再依計畫取量。需要加熱的單品分別按標示處理。");
        }
        else
        {
            if (grain.Length > 0) steps.Add($"先準備煮熟的{Join(grain)}，分出這餐的份量。");
            if (meat.Length > 0) steps.Add($"將{Join(meat)}另外處理並徹底煮熟，生熟食分開。");
            if (veg.Length > 0) steps.Add($"將{Join(veg)}洗淨切成小塊，分批蒸至熟軟。");
            if (steps.Count == 0) steps.Add($"分別準備{description}，包裝品依標示調理。");
            steps.Add("各項按飲食計畫分開盛裝，保留原味。");
        }
        var fullTitle = source == "self_cook" && items.Length == foods.Length && veg.Length > 0 ? "清蒸便當" : title;
        if (cards.All(c => c.Title != fullTitle)) cards.Add(new(fullTitle, foods, [title, .. steps]));
        if (cards.Count == 1 && grain.Length == 1 && veg.Length > 0 && grain[0] is "白飯" or "米飯" or "糙米飯")
        {
            var mixedTitle = veg[0] + "拌飯";
            var next = source switch
            {
                "eat_out" => $"分開點{grain[0]}和熟{veg[0]}，請店家將菜切小段。",
                "convenience_store" => $"取一份{grain[0]}和已熟的{veg[0]}，按包裝標示準備。",
                _ => $"將{veg[0]}切細煮熟，另備熱{grain[0]}。"
            };
            if (cards[0].Title != mixedTitle) cards.Add(new(mixedTitle, [grain[0],veg[0]],
                [next, $"將瀝乾的{veg[0]}和飯拌勻，按飲食計畫分量取用。"]));
        }
        return cards.ToArray();
    }

    private static NutritionWorkflowResult Result(string summary, IReadOnlyList<RecipeCard> cards, string note, string source) => new()
    {
        SummaryText = summary,
        RecipeCards = cards,
        RecipeNote = note,
        ReportText = string.Join("\n\n", cards.Select(card => $"### {card.Title}\n\n{string.Join("、", card.Ingredients.Select(Plain))}\n\n{string.Join(" ", card.Steps)}"))
            + $"\n\n{note}\n\n[飲食搭配參考]({source})",
        Citations = [JsonSerializer.SerializeToElement(new { url = source })]
    };
}

