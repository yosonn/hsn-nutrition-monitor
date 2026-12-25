using System.Globalization;
using API_HSN_DDM.Services;
using WEB_HSN.Services.Hsn;

namespace Expo.HSN.Engine;

// Only existing labels and these fixed choices may be supplied to the anonymous
// demo. No user-entered ingredient text, uploaded measurements or medical history.
internal static class ExpoCorrections
{
    internal sealed record Choice(string Group,string Text);
    private static readonly (string Group,string[] Items)[] Groups =
    [
        ("主食",["白飯","糙米飯","麵條","米粉","水餃","地瓜","馬鈴薯","玉米","吐司"]),
        ("豆魚蛋肉",["雞腿","雞胸肉","鴨肉","牛肉","豬肉","排骨","鯖魚","鮭魚","蝦仁","蛤蜊","煎蛋","水煮蛋","滷蛋","豆腐","豆乾"]),
        ("蔬菜",["高麗菜","青江菜","青花菜","四季豆","紅蘿蔔","白蘿蔔","小黃瓜","小番茄","生菜","洋蔥","豆芽菜","香菇","木耳","青蔥","蒜頭"]),
        ("水果與其他",["蘋果","香蕉","橘子","葡萄柚","花生","牛奶","豆漿","酸辣湯","高湯","草莓","味噌湯"]),
        ("豆魚蛋肉",["煎魚","清蒸魚","肉丸"]),
        ("主食",["美式鬆餅","格子鬆餅"]),
        ("蔬菜",["香菜"]),
        ("飲品",["無糖豆漿","無糖綠茶","無糖紅茶","無糖黑咖啡","100%柳橙汁"]),
        ("水果與其他",["藍莓","鳳梨","西瓜","奇異果","木瓜","甜瓜","柳橙","葡萄","覆盆子","黑莓","梨"]),
        ("蔬菜",["櫛瓜","球芽甘藍","酪梨"]),
        ("豆魚蛋肉",["煎培根","牛絞肉","豬絞肉","魚肉"])
    ];
    private static readonly string[] Keys=Groups.SelectMany(g=>g.Items).ToArray();
    public static readonly Choice[] List=Groups.SelectMany(g=>g.Items.Select(x=>new Choice(x is "牛奶" or "豆漿" ? "飲品" : g.Group,TaiwanFoodDisplay.Text(x)))).ToArray();

    public static bool TryRevise(ExpoResult first, string request, string grams, out ExpoResult? correction)
    {
        correction=null;
        if(request=="restore")return true;
        if(request.Length is <2 or >160||grams.Length>4||
           !int.TryParse(grams,NumberStyles.None,CultureInfo.InvariantCulture,out var weight)||weight is <1 or >3000)return false;
        var terms=new List<string>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var tokens=request.Split(',');
        if(tokens.Length is 0 or >16)return false;
        var originals=(first.SourceIngredients??"").Split('、');
        foreach(var token in tokens)
        {
            if(token.Length is <2 or >3||!int.TryParse(token.AsSpan(1),NumberStyles.None,CultureInfo.InvariantCulture,out var index))return false;
            var value=token[0] switch
            {
                'o' when index>=0&&index<first.Ingredients.Length =>
                    originals.FirstOrDefault(s=>TaiwanFoodDisplay.Text(s.Trim())==first.Ingredients[index])??first.Ingredients[index],
                'a' when index>=0&&index<Keys.Length => Keys[index],
                _=>null
            };
            if(string.IsNullOrWhiteSpace(value)||!seen.Add(TaiwanFoodDisplay.Text(value)))return false;
            terms.Add(value);
        }
        var labels=terms.Select(t=>TaiwanFoodDisplay.Text(t)).ToArray();
        var changed=!labels.SequenceEqual(first.Ingredients);
        if(!changed&&first.WeightG==weight)return true;
        var originalTitle=first.SourceName??first.Name;
        // Do not name a deleted ingredient in the new title or let it re-enter alerts.
        // Preserve cooking assumptions if a side is changed but the rice meal remains.
        var rice=terms.Any(t=>t is "白飯" or "米飯" or "白米" or "糙米飯" or "糙米" or "五穀飯");
        var riceMeal=rice&&(originalTitle.Contains('飯')||originalTitle.Contains("便當",StringComparison.Ordinal));
        var title=!changed ? originalTitle : terms.Count==1 ? terms[0]
            : riceMeal ? (originalTitle.Contains("原味",StringComparison.Ordinal)?"原味自選便當":"自選便當")
            : string.Join("、",terms.Take(2))+(terms.Count>2?"等":"");
        var ingredients=string.Join("、",terms);
        ExpoNutrients nutrition;
        var basis=first.Basis;
        if(!changed&&first.WeightG is decimal prior&&prior>0)
        {
            decimal? Scale(decimal? x)=>x.HasValue?decimal.Round(x.Value*weight/prior,2,MidpointRounding.AwayFromZero):null;
            var n=first.Nutrients;
            nutrition=new(Scale(n.Kcal),Scale(n.Protein),Scale(n.Carbs),Scale(n.Fat),Scale(n.Sodium),Scale(n.Fiber));
        }
        else
        {
            // Do not call the language model on every edit. Never keep a nutrient
            // associated with the previous ingredients after changing an item.
            var estimate=MixedMealNutritionReference.EstimateSelection(title,terms.ToArray(),weight);
            var values=estimate?.Values;
            basis=ExpoBasis.From(estimate);
            nutrition=new(values?.CaloriesKcal,values?.ProteinG,values?.CarbsG,values?.FatG,values?.SodiumMg,values?.FiberG);
        }
        correction=first with {Name=TaiwanFoodDisplay.Text(title),Ingredients=labels,WeightG=weight,Nutrients=nutrition,
            SourceName=title,SourceIngredients=ingredients,Points=changed?[]:first.Points,Basis=basis,IsAdjusted=true,Summary="",Detail=null,Alerts=[],ReportConflicts=null};
        return true;
    }
}
