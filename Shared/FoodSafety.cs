using System.Text;
using System.Text.RegularExpressions;

namespace HSN.FoodSafety;

// Explicit green variants share a lookup key. Never infer colour from an
// unqualified hand-written 花椰菜 or override an explicit white variety.
public static class FoodLookupTerms
{
    private static readonly Regex GreenFlorets = new(
        @"(?<!新)西[蘭兰]花|[綠绿]色?花椰菜", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static string Canonical(string value) =>
        value.Contains("花", StringComparison.Ordinal) ? GreenFlorets.Replace(value, "青花菜") : value;
}

public sealed record FoodSafetyChoice(int Id, string Name, string Kind);
public sealed record MedicationChoice(int Id, string Ingredient, string DisplayName, string Category, string Keywords, bool HasRules);
public sealed record FoodSafetySelection(int[] DiseaseIds, int[] RestrictionIds, int[] MedicationIds);
public sealed record FoodSafetyProfile(FoodSafetyChoice[] Choices, MedicationChoice[] Medications,
    FoodSafetySelection Selection, string Revision, string? PreviousMedicationNote)
{
    public string[] SelectedIngredients() => Medications.Where(m => Selection.MedicationIds.Contains(m.Id))
        .Select(m => m.Ingredient).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
}
public sealed record FoodSafetyUpdate(string Revision, FoodSafetySelection Selection);
public sealed record FoodSafetyDay(DateOnly Date, int? LogId = null);
public sealed record FoodSafetyCheck(string? MealName, string? Ingredients);

public sealed record FoodSafetyRule(string Id, string Kind, string Subject, string Food, string[] Terms,
    int Severity, string Action, string Impact, string Advice, string SourceTitle, string SourceUrl);

public sealed record FoodConflict(string RuleId, string Kind, string Subject, string Food, string MatchedTerm,
    int Severity, string Action, string Impact, string Advice, string SourceTitle, string SourceUrl,
    int? LogId = null, DateTime? RecordTime = null, string? MealType = null, string? MealName = null);

internal static class KidneyDietReference
{
    internal const string Url = "https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease";
    private static readonly string[] Conditions = ["腎臟病", "腎病", "腎功能不全", "透析", "腎衰竭"];
    internal static bool Applies(string label) => Conditions.Any(term => label.Contains(term, StringComparison.Ordinal));
}

public static class FoodSafetyMatcher
{
    private static readonly char[] Separators = ['、', ',', '，', '\r', '\n', '；', ';', '/', '／', '＋', '+', '｜', '|'];
    private static readonly string[] Negations = ["不含", "不添加", "未添加", "不加", "無添加", "未含", "無", "去除", "不要", "去", "植物性", "仿", "素"];
    private static readonly Regex EnglishNegation = new(@"\b(?:no|without) +$");

    public static IEnumerable<string> FoodLabels(string? name, string? ingredients) =>
        new[] { name, ingredients }.OfType<string>();

    public static IReadOnlyList<FoodConflict> Check(IEnumerable<FoodSafetyRule> rules, IEnumerable<string> labels)
    {
        var foods = NormalizeLabels(labels);
        return Conflicts(rules,foods)
            .OrderByDescending(conflict => conflict.Severity).ThenBy(conflict => conflict.Subject, StringComparer.Ordinal)
            .ThenBy(conflict => conflict.Food, StringComparer.Ordinal).ToArray();
    }

    public static bool RecipeHasConflict(IEnumerable<string[]> groupTerms, IEnumerable<string> labels)
    {
        var foods = NormalizeLabels(labels);
        return groupTerms.Any(terms => FindTerm(foods, terms) is not null || WrapperRisk(foods,terms) is not null);
    }

    private static string[] NormalizeLabels(IEnumerable<string> labels) =>
        labels.SelectMany(label => label.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            .Select(NormalizeFood).Where(label => label.Length > 0).Distinct().ToArray();

    // Only extend whole-family catalogs. If a practitioner has registered
    // one term (e.g. a named fish), it must not expand to the entire class.
    private static readonly (string A,string B,string[] More)[] RelatedTerms =
    [
        ("=蛋","水煮蛋",["=蛋白液","=煮蛋","=熟蛋","=醬煮蛋","=半顆煮蛋","蛋奶酥","蛋液","蛋花湯","=雞蛋白"]),
        ("=魚","鯖魚",["秋刀魚","鰻魚","鰻飯","鯽魚","鯪魚","鰹魚","鯧魚","鯉魚","鱔魚","鯰魚","旗魚","鱒魚","鯊魚","魚餅","=魚子","魚子醬","魚酥"]),
        ("牛肉","牛排",["牛百葉","牛肋排","牛肋條","牛排骨","牛五花","牛心肉","牛筋丸","牛肩肉"]),
        ("豬肉","豬腳",["豬肋排","豬軟骨","豬血","豬耳","豬舌","豬腦","豬肝","豬肚","豬心","豬腰","豬腸","豬油","爌肉","控肉","焢肉"]),
        ("雞腿","鴨肉",["雞塊","雞柳","雞腳","雞肝","=雞皮","雞胗","雞心","雞爪","雞軟骨","鴨掌","鴨血","鴨肝","鴨腸","鵝肝","鵝腿"]),
        ("羊肉","雞湯",["=五花肉","肉丸","肉排","碎肉","里肌肉","里脊肉","紅燒肉","風乾肉","香腸","臘腸","肉醬","=生肉片","=肉汁","=海鮮","=生鮮海鮮","=涼拌海鮮"]),
        ("豆漿","黃豆",["豆豉","黃豆醬","黃豆仁","豆腐乳","豆干"]),
        ("牛奶","起司",["=牛乳","=全脂牛乳","=低脂牛乳","=脫脂牛乳","=奶凍","蛋奶酥","酸奶","優酪","乳糖牛奶"]),
        // Whole bun names only. Rice burgers, patties, and gluten-free descriptions are distinct labels.
        ("麵包","麵粉",["=漢堡包","=hamburger bun","=hamburger buns","=burger bun","=burger buns"]),
        ("小麥","麩質",["=麵","=意麵","=炒麵","=泡麵","=湯麵","=麵線","=麵皮","=細麵","=寬麵","蛋麵","麵線糊","油麵","陽春麵","拉麵"])
    ];
    private static IEnumerable<string> FoodTerms(string[] terms)
    {
        foreach (var term in terms)
            if (!term.StartsWith('!')) yield return term;
        foreach(var (a,b,more) in RelatedTerms)
            if(terms.Contains(a)&&terms.Contains(b))
                foreach(var alias in more)
                    if(!terms.Contains(alias))yield return alias;
    }

    // An outer wrapper may contain wheat flour. Never infer fillings, other
    // allergens or portions from the name. Keep it separate from direct hits.
    private static readonly Regex Wrappers = new(
        @"(?:^|[配和與佐搭])(?:手工|冷凍|現包|素食|素|鮮肉|豬肉|牛肉|高麗菜|韭菜|玉米|蝦仁|鮮蝦|蔬菜|白菜|酸辣|紅油|清湯|煎|炸|水煮)*(?<wrapper>水餃|餃子|蒸餃|煎餃|鍋貼|餛飩|雲吞|扁食)(?:皮|湯|乾麵|湯麵|麵)?(?:$|[配和與佐搭附]|套餐|定食|便當|餐盒)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking,TimeSpan.FromMilliseconds(80));
    private static string? WrapperRisk(string[] foods,string[] terms)
    {
        if(!terms.Contains("小麥")||!terms.Contains("麩質")||!terms.Contains("麵粉")) return null;
        foreach(var food in foods)
        {
            if(terms.Any(t=>t.StartsWith('!')&&Matches(food,t[1..])))continue;
            var match=Wrappers.Match(food);
            if(match.Success)return match.Groups["wrapper"].Value;
        }
        return null;
    }

    private static IEnumerable<FoodConflict> Conflicts(IEnumerable<FoodSafetyRule> rules,string[] foods)
    {
        foreach (var rule in rules)
        {
            if(FindTerm(foods,rule.Terms) is { } direct)
            {
                yield return new(rule.Id,rule.Kind,rule.Subject,rule.Food,direct,rule.Severity,rule.Action,
                    rule.Impact,rule.Advice,rule.SourceTitle,rule.SourceUrl);
            }
            else if(rule.Kind=="allergy" && WrapperRisk(foods,rule.Terms) is { } wrapper)
            {
                yield return new(rule.Id,rule.Kind,rule.Subject,wrapper+"外皮",wrapper,rule.Severity,rule.Action,
                    wrapper+"的外皮可能含小麥麵粉，照片看不出實際配方。","對含麩質穀物過敏，未確認配方前請勿食用。",
                    "食藥署｜餃皮配方例（R2200801、R2201101）","https://data.gov.tw/dataset/8543");
            }
        }
    }

    private static bool IsDifferentFood(string food,string key,int index)
    {
        var after=food.AsSpan(index+key.Length);
        var before=food.AsSpan(0,index);
        if((key is "雞腿" or "雞肉" or "雞油")&&after.StartsWith("菇",StringComparison.Ordinal))return true;
        if(key=="蛋餅"&&after.StartsWith("皮",StringComparison.Ordinal))return true;
        if((key is "雞蛋" or "蛋花")&&(food is "雞蛋花" or "雞蛋花茶"))return true;
        if(key=="排骨"&&(before.EndsWith("牛",StringComparison.Ordinal)||before.EndsWith("羊",StringComparison.Ordinal)))return true;
        if(key=="五花肉"&&(before.EndsWith("牛",StringComparison.Ordinal)||before.EndsWith("羊",StringComparison.Ordinal)))return true;
        if((key is "肉丸" or "肉排" or "肉醬" or "香腸" or "雞塊")&&
           (before.EndsWith("植物",StringComparison.Ordinal)||before.EndsWith("植物性",StringComparison.Ordinal)||
            before.EndsWith("豆製",StringComparison.Ordinal)||before.EndsWith("純素",StringComparison.Ordinal)))return true;
        if(key=="milk"&&PlantMilk.IsMatch(food[..index]))return true;
        if((key is "麵包" or "餅乾" or "義大利麵" or "意大利麵" or "麵條" or "吐司" or "拉麵" or "烏龍麵")&&
           (before.EndsWith("無麩質",StringComparison.Ordinal)||before.EndsWith("不含麩質",StringComparison.Ordinal)))return true;
        return false;
    }
    private static readonly Regex PlantMilk = new(
        @"\b(?:soy|soya|oat|coconut|almond|rice|plant[- ]based|cashew|pea|hazelnut)[ -]+$",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);

    // A less specific image result still carries evidence for the food family.
    // Anchor the whole expression at a dish boundary. Matching the single
    // character 魚 anywhere would also catch squid, shapes and flavour names.
    private const string DishStart = @"(?:^|[配和與佐搭])(?<label>";
    private const string DishEnd = @")(?=$|[配和與佐附搭]|便當|套餐|定食|餐盒|蓋飯|飯|麵|粥|沙拉|三明治|漢堡)";
    private static readonly Regex GenericFish = new(DishStart +
        @"(?:香煎|乾煎|酥煎|油煎|煎|烤|鹽烤|燒烤|香烤|蒸|清蒸|水煮|紅燒|糖醋|酥炸|炸|滷|炭烤)?" +
        @"(?:魚|鮮魚|海魚|全魚|帶骨魚塊|帶骨魚|魚類|魚塊|魚湯|魚頭|魚下巴|魚肚|魚乾|魚骨|魚尾)" +
        @"(?:\((?:魚種|種類)(?:未明|待確認)\))?" + DishEnd, RegexOptions.CultureInvariant);
    // Use an explicit shrimp/crab dish or preparation, never a substring
    // such as 蟹 in 蟹味菇. Seafood by itself is not evidence of a crustacean.
    private static readonly Regex GenericShell = new(DishStart +
        @"(?:清蒸|鹽烤|川燙|水煮|白灼|蒜蓉|蒜泥|蒜香|椒鹽|乾燒|紅燒|辣炒|油爆|酥炸|鳳梨|咖哩|奶油|香煎|蒸|煎|炒|炸|烤|燙)?" +
        @"(?:帶骨|帶殼|去殼)?(?:蝦|大蝦|蝦子|蝦球|蝦餃|蝦排|蝦捲|蝦湯|蝦餅|蝦鬆|蟹|蟹腳|蟹腿|花蟹|沙公|沙母|螃蟹|大蟹|大閘蟹)(?:煲)?" + DishEnd, RegexOptions.CultureInvariant);
    private static readonly Regex GenericMeat = new(DishStart +
        @"(?:烤|燒|滷|烘|煎|燙|炒|炸|蒸)?(?:肉|肉類|肉片|肉塊|肉絲|肉餡|肉末|絞肉|肉餅|帶骨肉|肉串)" +
        @"(?:\((?:肉種|種類)(?:未明|待確認)\))?" + DishEnd, RegexOptions.CultureInvariant);

    private static string? FindTerm(string[] foods, string[] terms)
    {
        bool Excluded(string food) => terms.Any(e => e.StartsWith('!') && Matches(food, e[1..]));
        var direct = FoodTerms(terms).FirstOrDefault(term => foods.Any(food => Matches(food, term) && !Excluded(food)));
        if (direct is not null) return direct.TrimStart('=');

        // Match the existing *group* vocabulary in SQL and the offline copy.
        // Do not infer pork, beef, dairy, or a specific fish from an unknown cut.
        var family = terms.Contains("=魚") && terms.Contains("鯖魚") ? GenericFish
            : terms.Contains("=蝦") && terms.Contains("龍蝦") ? GenericShell
            : terms.Contains("羊肉") && terms.Contains("羊排") && terms.Contains("雞湯") ? GenericMeat
            : null;
        if (family is null) return null;
        foreach (var food in foods)
        {
            var match = family.Match(food);
            if (match.Success && !Excluded(food)) return match.Groups["label"].Value;
        }
        return null;
    }

    private static bool Matches(string food, string term)
    {
        // A leading "=" is an exact food label. Short generic terms otherwise generate false matches.
        var exact = term.StartsWith('=');
        var key = NormalizeFood(exact ? term[1..] : term);
        if (key.Length == 0) return false;
        if (exact) return food == key;
        for (var start = 0; start < food.Length;)
        {
            var index = food.IndexOf(key, start, StringComparison.Ordinal);
            if (index < 0) return false;
            var end = index + key.Length;
            var ascii = char.IsAsciiLetterOrDigit(key[0]);
            var boundary = !ascii ||
                ((index == 0 || !char.IsAsciiLetterOrDigit(food[index - 1])) &&
                 (end == food.Length || !char.IsAsciiLetterOrDigit(food[end])));
            var before = food.AsSpan(0, index);
            var after = food.AsSpan(end);
            // The catalog includes both 小龍蝦 and 龍蝦. The shorter alias
            // must not undo a negation on the longer one.
            int startOfLabel = key.StartsWith("龍蝦", StringComparison.Ordinal) && before.EndsWith("小", StringComparison.Ordinal)
                ? index - 1 : index;
            if (boundary && !IsDifferentFood(food,key,index) && !Negations.Any(prefix => food.AsSpan(0, startOfLabel).TrimEnd().EndsWith(prefix, StringComparison.Ordinal)) &&
                !(key=="龍蝦" && after.StartsWith("菇", StringComparison.Ordinal)) &&
                !after.TrimStart().StartsWith("風味", StringComparison.Ordinal) &&
                (!ascii || (!EnglishNegation.IsMatch(before) && !after.StartsWith("-free", StringComparison.Ordinal)))) return true;
            start = end;
        }
        return false;
    }

    public static string Normalize(string value) =>
        Regex.Replace(value.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"\s+", "");

    private static string NormalizeFood(string value)
    {
        var spaced = Regex.Replace(value.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"\s+", " ").Trim();
        return FoodLookupTerms.Canonical(Regex.Replace(spaced, @"(?<=\p{IsCJKUnifiedIdeographs}) (?=\p{IsCJKUnifiedIdeographs})", "")
            .Replace('无','無').Replace('虾','蝦').Replace('龙','龍').Replace('鱼','魚')
            .Replace('鸡','雞').Replace('鸭','鴨').Replace('猪','豬').Replace('鲜','鮮').Replace('酱','醬')
            .Replace('贝','貝').Replace('麦','麥').Replace('饺','餃').Replace('风','風').Replace('汤','湯')
            .Replace("芝士", "起司", StringComparison.Ordinal)
            .Replace("起士", "起司", StringComparison.Ordinal));
    }

    public static string SeverityLabel(int severity) => severity switch { 3 => "嚴重警示", 2 => "注意搭配", _ => "飲食提醒" };
    public static string KindLabel(string kind) => kind switch
    {
        "medication" => "藥物", "allergy" => "過敏原", "condition" => "慢性病", _ => "飲食禁忌"
    };

    public static bool IsSourceLink(string url) =>
        url == "/profile#food-safety" || (Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == "https");
}

public static class FoodSafetyReportText
{
    private static readonly Regex EmptyAdvice = new(
        @"(?m)^#{1,6}\s*下一餐可以做什麼[ \t]*\r?\n(?:[ \t]*\r?\n)*(?=^#|\z)");

    public static string Clean(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return "";
        var text = source
            .Replace("點餐時問清配料、醬料和共用器具。", "", StringComparison.Ordinal)
            .Replace("若有包裝標示或實秤份量，可補進日誌，讓下次比較更完整。", "", StringComparison.Ordinal)
            .Replace("有包裝或秤重資料時，可在餐點詳情更新估算值。", "", StringComparison.Ordinal);
        return EmptyAdvice.Replace(text, "").Trim();
    }
}
