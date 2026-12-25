namespace API_HSN_DDM.Services;

internal static partial class MixedMealNutritionReference
{
    // Exact edible portions, per 100 grams. Lookups must not turn 年糕湯、
    // 芋泥麵包 or a package of dry noodles into their plain cooked counterparts.
    // References are separate from the original estimates for complete dishes.
    private static readonly Ingredient[] ExtraComponents =
    [
        new(Group.Starch, new("USDA FNDDS 2708352 意麵（以煮熟麵條估算）",new(137,4.51m,25.01m,2.06m,236,1.2m)), "意麵","熟意麵"),
        new(Group.Starch, new("USDA FNDDS 2708357 熟義大利麵",new(157,5.76m,30.68m,.92m,232,1.8m)), "義大利麵","義大利麵條","蝴蝶麵","筆管麵","螺旋麵"),
        new(Group.Starch, new("USDA FNDDS 2708856 奶油醬義大利麵",new(154,4.03m,16.85m,7.7m,266,.9m)), "奶油義大利麵","奶油意麵","奶油意面","白醬義大利麵"),
        new(Group.Starch, new("USDA FNDDS 2707599 烤白麵包",new(293,10.36m,54.07m,3.94m,495,2.5m)),
            "烤麵包","烤白麵包","烤白吐司","烤吐司","烤土司"),
        new(Group.Starch, new("USDA FNDDS 2707598 白麵包",new(267,9.43m,49.2m,3.59m,450,2.3m)), "麵包","白麵包"),
        new(Group.Starch, new("USDA FNDDS 2707709 全麥麵包",new(254,12.3m,43.1m,3.55m,430,6)), "全麥麵包","全麥吐司"),
        new(Group.Starch, new("食藥署 Q0100101 年糕（以寧波年糕估算）",new(220,3.9m,49.7m,.6m,62,.6m)), "年糕","寧波年糕","年糕片"),
        new(Group.Starch, new("USDA FNDDS 2709492 馬鈴薯泥",new(114,2.15m,17.6m,4.07m,210,1.2m)), "馬鈴薯泥","薯泥","奶油馬鈴薯泥"),
        new(Group.Starch, new("USDA FNDDS 2709385 煮馬鈴薯",new(126,1.87m,20.45m,4.25m,166,1.4m)), "煮馬鈴薯","燉馬鈴薯","燉煮馬鈴薯","小馬鈴薯","紅皮小馬鈴薯"),
        new(Group.Starch, new("USDA FNDDS 2709456 薯條",new(225,2.5m,23.23m,14.07m,295,1.8m)), "薯條","炸薯條","炸馬鈴薯","炸馬鈴薯塊"),
        new(Group.Garnish, new("USDA FNDDS 2707697 烤麵包丁",new(465,10.8m,63.5m,18.3m,1333,5)), "麵包丁","烤麵包丁","蒜香麵包丁"),
        new(Group.Garnish, new("USDA FNDDS 2705728 帕瑪森起司粉",new(412,29.87m,8.36m,28.75m,1398,0)), "帕瑪森起司粉","帕瑪森起司碎","帕瑪森起司"),
        new(Group.Garnish, new("USDA FNDDS 2710154 奶油",new(743,.85m,.06m,82.2m,524,0)), "奶油","奶油塊"),
        new(Group.Main, new("USDA SR Legacy 174205 蟹肉（以濕熱烹調藍蟹可食部估算）",new(83,17.88m,0,.74m,395,0)), "蟹肉","熟蟹肉","蟹腳肉")
    ];

    private static readonly Ingredient InstantSoup = new(Group.Starch,
        new("USDA FNDDS 2709152 泡麵（已加水，含湯）",new(66,1.53m,9.04m,2.64m,282,.4m)), "泡麵","湯泡麵");

    // Whether the older partial-match path could attribute a substantial
    // part of the plate to other ingredients. Unresolved mains must go
    // through the regular estimate path instead of being counted as tofu,
    // greens or an egg garnish. A false return preserves the original path.
    internal static bool TryAdditionalPlate(string title, string? ingredients,
        out IReadOnlyList<LeftoverComposition.Food>? plan)
    {
        plan=null;
        var labels=Labels(ingredients);
        if(labels.Length is < 2 or > 12 || LeftoverComposition.IsPreparedDish(title,ingredients) ||
           title.Contains("蛋餅",StringComparison.Ordinal) || title.Contains("麻婆豆腐",StringComparison.Ordinal))return false;
        bool soup=title.EndsWith('湯') || title.Contains("湯麵",StringComparison.Ordinal);
        var items=new List<(string Label,Ingredient Item)>();
        bool extra=false, obstacle=false, unresolvedMain=false;
        foreach(var term in labels)
        {
            if(LeftoverComposition.IsNonPortion(term))continue;
            var key=NormalizeIngredient(term,title);
            var food=ExtraComponents.FirstOrDefault(x=>x.Aliases.Contains(key,StringComparer.Ordinal));
            if(food is null && key is "泡麵" or "湯泡麵"){
                if(title.IndexOfAny(['乾','拌','炒'])>=0 || labels.Any(v=>Stock.Aliases.Contains(v)))return true;
                food=InstantSoup;
            }
            if(food is null && soup && key is "魚片" or "魚塊")
                food=Match("熟魚肉");
            if(food is not null)extra|=food.Group!=Group.Garnish;
            else{
                food=Match(key);
                if(food is null){
                    if(key is "飯" or "白米飯")food=Match("白飯");
                    else if(key is "蝦" or "蝦肉")food=Match("白蝦");
                    else if(key is "絞肉" or "肉末" or "碎肉")food=UnspecifiedGroundMeat;
                    else food=PlatedItem(key,out _);
                    if(food?.Group==Group.Starch && key is not ("玉米" or "甜玉米" or "飯" or "白米飯"))
                        extra=true;
                }
            }
            if(food is null){
                if(key is "大蟹" or "帶殼大蟹" or "螃蟹" or "龍蝦尾" or "帶骨魚肉" or "生肉片" or "墨西哥薄餅") return true;
                if(key is "魚丸" or "蟹肉棒" or "鯽魚" or "肉排" or "烤羊排" or "羊肉" or "鴨肝" or "鴨掌" or "香料飯" or
                    "薯餅" or "燉飯" or "拌飯" or "魚排" or "牛肉漢堡排" or "魚片" or "火腿")
                    unresolvedMain=true;
                if(key is not ("調味" or "配料" or "佐料" or "芝麻" or "鹽" or "胡椒" or "香料" or "醬料" or "醬汁" or "蔥末"))
                    obstacle=true;
                continue;
            }
            if(items.Any(v=>v.Item.Reference==food.Reference))obstacle=true;
            items.Add((term,food));
        }
        if(unresolvedMain && !items.Any(x=>x.Item.Group==Group.Main))return true;
        if(!extra)return false;
        if(obstacle||items.Count<2||!items.Any(x=>x.Item.Group is Group.Main or Group.Starch or Group.Egg))return true;
        if(soup&&items.All(x=>x.Item.Group!=Group.Broth&&x.Item!=InstantSoup))items.Add(("高湯",Stock));
        if(title.Contains('飯')&&!items.Any(x=>x.Item.Group==Group.Starch))return true;
        var counts=items.GroupBy(x=>x.Item.Group).ToDictionary(g=>g.Key,g=>g.Count());
        var total=counts.Keys.Sum(Share);
        plan=items.Select(x=>new LeftoverComposition.Food(x.Label,
            (decimal)Share(x.Item.Group)/total/counts[x.Item.Group],x.Item.Reference)).ToArray();
        return true;
    }
}
