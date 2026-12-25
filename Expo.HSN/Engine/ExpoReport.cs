using System.Text.RegularExpressions;
using API_HSN_DDM.Configs;
using Microsoft.Extensions.Options;
using System.Text.Json;
using HSN.FoodSafety;
using HSN.Leftovers;
using API_HSN_DDM.Contracts;
using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Services;
using Microsoft.Extensions.Logging.Abstractions;
using WEB_HSN.Services.Hsn;

namespace Expo.HSN.Engine;

/// <summary>Temporary session records use the same nutrition, safety and suggestion logic as the local site.</summary>
internal static class ExpoReport
{
    // Keep deterministic ordering in anonymous sessions, even when several actions apply.
    private sealed class NoAdditionalInference : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            throw new InvalidOperationException("匿名情境只使用本機規則排序。");
    }

    private static readonly LocalReportRanker Ranker = new(new NoAdditionalInference(),
        NullLogger<LocalReportRanker>.Instance);

    internal sealed record Entry(string Id, ExpoResult Original, string Meal, int[] Left);
    internal sealed record Day(ExpoNutrients Totals, string Brief, string Detail, object[] Items);
    internal static bool MealType(string meal) => meal is "早餐" or "午餐" or "晚餐" or "點心" or "宵夜";

    internal static async Task<(string Brief, string Detail)> BuildAsync(ExpoResult result, string profile, CancellationToken ct)
    {
        var analysis = await AnalyzeAsync([new("", result, "", [])], profile, false, ct);
        return (analysis.Brief, analysis.Detail);
    }

    private static DietLogDetailDto OriginalRow(ExpoResult r)
    {
        var n = r.Nutrients;
        NutritionValues estimate = new()
        {
            CaloriesKcal = n.Kcal, ProteinG = n.Protein, CarbsG = n.Carbs,
            FatG = n.Fat, SodiumMg = n.Sodium, FiberG = n.Fiber
        };
        return new()
        {
            MealName = r.Name, Ingredients = string.Join("、", r.Ingredients),
            FoodWeight = r.WeightG, TotalCalories = n.Kcal, Protein = n.Protein, Carbs = n.Carbs,
            Fat = n.Fat, Sodium = n.Sodium, Fiber = n.Fiber,
            EstimatedNutrients = MealNutritionEstimator.Fill(new(), estimate).EstimatedMask
        };
    }

    private static LeftoverComponentDto[] Components(ExpoResult result)
    {
        var row = OriginalRow(result);
        row.MealName = result.SourceName ?? row.MealName;
        row.Ingredients = result.SourceIngredients ?? row.Ingredients;
        var original = Amounts(result);
        var candidates = LeftoverComposition.Allocate(LeftoverComposition.Plan(row), original, null);
        // Never pretend to know a nutrient breakdown that the analyser could not allocate.
        // A single whole-meal control remains available for such dishes.
        var projected = LeftoverAmounts.FromComponents(candidates.Select(x => x with { RemainingPercent=100m }).ToArray());
        return candidates.Length > 1 && projected == original.Scale(1m)
            ? candidates : [new("整份餐點", null, original)];
    }

    internal sealed record PhotoAssessment(string Status, int[]? Left = null);

    internal static async Task<PhotoAssessment> ComparePhotosAsync(HttpClient foodnet, ExpoResult meal,
        byte[] before, byte[] after, CancellationToken ct)
    {
        var local = new Uri("http://127.0.0.1:18010/");
        if (foodnet.BaseAddress != local || !ImageInputValidator.TryDetectContentType(before,out var beforeType) ||
            !ImageInputValidator.TryDetectContentType(after,out var afterType)) throw new InvalidDataException();
        var provider = new QwenVlmImageRecognitionProvider(foodnet, Options.Create(new QwenVlmOptions
        {
            BaseUrl=local.AbsoluteUri,ApiKeyHeader="x-api-key",TimeoutSeconds=75
        }));
        var original=OriginalRow(meal);
        original.MealName=meal.SourceName??original.MealName;
        original.Ingredients=meal.SourceIngredients??original.Ingredients;
        var plan=LeftoverComposition.Plan(original);
        var result=await provider.CompareLeftoverAsync(
            new() { Bytes=before, ContentType=beforeType, FileName="before" },
            new() { Bytes=after, ContentType=afterType, FileName="after" },
            plan.Select(x=>x.Name).ToArray(),ct);
        if(result.Status=="different")return new("different");
        if(result.Status!="estimated" || result.RemainingPercent is not int percent || percent is <0 or >100)
            return new("uncertain");

        // Same component order and reconciliation as the DDM photo endpoint.
        // A single whole-meal estimate cannot describe several different leftovers.
        var parts=Components(meal);
        if(parts.Length!=plan.Count || plan.Count==0)
            return parts.Length==1 && percent is 0 or 100 ? new("estimated",[percent]) : new("uncertain");
        var fractions=result.ComponentPercents;
        if(fractions?.Count!=plan.Count)
            return plan.Count==1 || percent is 0 or 100
                ? new("estimated",Enumerable.Repeat(percent,parts.Length).ToArray()) : new("uncertain");
        if(fractions.Any(x=>x is <0 or >100))return new("uncertain");
        fractions=LeftoverComposition.Reconcile(plan,fractions,result.ObservedComponents,percent);
        if(fractions.Any(x=>x is null or <0 or >100))return new("uncertain");
        return new("estimated",fractions.Select(x=>(int)Math.Round(x!.Value,MidpointRounding.AwayFromZero)).ToArray());
    }

    internal static string[] Portions(ExpoResult r) => Components(r).Select(p => TaiwanFoodDisplay.Text(p.Name)).ToArray();

    // A read-only explanation of the same component model used by Row().
    // Keep every displayed column in step with the rounded, authoritative net
    // total. This is never an input for another calculation or a desktop import.
    internal static ExpoNutrients[] PerFood(ExpoResult result, ExpoNutrients net, int[]? left = null)
    {
        var parts = Components(result);
        if (parts.Length < 2 || (left is { Length: > 0 } && left.Length != parts.Length) ||
            parts.Select(p => TaiwanFoodDisplay.Text(p.Name)).Distinct().Count()!=parts.Length)
            return [];
        var fractions = parts.Select((_,i) => left is { Length: > 0 } ? 1m - left[i]/100m : 1m).ToArray();
        if (fractions.Any(x => x is < 0m or > 1m)) return [];
        decimal?[] Split(decimal? total, Func<LeftoverAmounts, decimal?> select)
        {
            decimal?[] values = new decimal?[parts.Length];
            if (total is null or <= 0 || total.Value != decimal.Round(total.Value,2)) return values;
            var amounts = parts.Select((p,i) => select(p.OriginalAmounts)*fractions[i]).ToArray();
            if (amounts.Any(x => x is null or < 0)) return values;
            var sum = amounts.Sum().GetValueOrDefault();
            if (sum <= 0 || Math.Abs(sum-total.Value) > .01m) return values;
            // Distribute at most one rounding unit to each nonzero component,
            // in descending order of its fractional remainder.
            var cents = total.Value * 100m;
            var exact = amounts.Select(x => x.GetValueOrDefault() * cents / sum).ToArray();
            var units = exact.Select(decimal.Floor).ToArray();
            var missing = (int)(cents-units.Sum());
            var positive = Enumerable.Range(0,units.Length).Where(i => exact[i]>0)
                .OrderByDescending(i => exact[i]-units[i]).ToArray();
            if (missing < 0 || missing > positive.Length) return values;
            foreach(var i in positive.Take(missing)) units[i]++;
            for(var i=0; i<units.Length; i++) values[i]=units[i]/100m;
            return values;
        }
        var kcal=Split(net.Kcal,x=>x.Calories);
        var protein=Split(net.Protein,x=>x.Protein);
        var carbs=Split(net.Carbs,x=>x.Carbs);
        var fat=Split(net.Fat,x=>x.Fat);
        var sodium=Split(net.Sodium,x=>x.Sodium);
        var fiber=Split(net.Fiber,x=>x.Fiber);
        return Enumerable.Range(0,parts.Length).Select(i=>
            new ExpoNutrients(kcal[i],protein[i],carbs[i],fat[i],sodium[i],fiber[i])).ToArray();
    }

    private static LeftoverAmounts Amounts(ExpoResult r) => new(r.WeightG,r.Nutrients.Kcal,r.Nutrients.Protein,
        r.Nutrients.Carbs,r.Nutrients.Fat,r.Nutrients.Sodium,r.Nutrients.Fiber);
    private static ExpoNutrients Net(DietLogDetailDto m)
    {
        decimal? Less(decimal? value, decimal? left) => m.IsLeftover is true ? value - left : value;
        return new(Less(m.TotalCalories,m.DeductedCalories), Less(m.Protein,m.DeductedProtein),
            Less(m.Carbs,m.DeductedCarbs),Less(m.Fat,m.DeductedFat),Less(m.Sodium,m.DeductedSodium),Less(m.Fiber,m.DeductedFiber));
    }

    internal static ExpoNutrients Sum(IEnumerable<ExpoNutrients> values)
    {
        var rows = values.ToArray();
        decimal? Add(Func<ExpoNutrients, decimal?> field) =>
            rows.Length == 0 || rows.Any(r => field(r) == null) ? null : rows.Sum(field);
        return new(Add(n=>n.Kcal),Add(n=>n.Protein),Add(n=>n.Carbs),Add(n=>n.Fat),Add(n=>n.Sodium),Add(n=>n.Fiber));
    }

    private static DietLogDetailDto Row(Entry entry, int index)
    {
        var meal = OriginalRow(entry.Original);
        meal.LogId = index + 1;
        meal.MealType = entry.Meal;
        if (entry.Left.Length == 0) return meal;
        var parts = Components(entry.Original);
        if (parts.Length != entry.Left.Length || entry.Left.Any(x => x < 0 || x > 100))
            throw new ArgumentException("不符合原餐點的剩餘比例。");
        if (entry.Left.All(x => x == 0)) return meal;
        var remaining = LeftoverAmounts.FromComponents(parts.Select((part,i) =>
            part with { RemainingPercent=entry.Left[i] }).ToArray()).CapAt(Amounts(entry.Original));
        meal.IsLeftover=true;
        meal.LeftoverWeight=remaining.Weight;
        meal.DeductedCalories=remaining.Calories;
        meal.DeductedProtein=remaining.Protein;
        meal.DeductedCarbs=remaining.Carbs;
        meal.DeductedFat=remaining.Fat;
        meal.DeductedSodium=remaining.Sodium;
        meal.DeductedFiber=remaining.Fiber;
        return meal;
    }

    // Show the same per-ingredient weights used by the desktop diary.
    // Never distribute a missing weight equally among ingredients.
    private static decimal?[] RemainingGrams(Entry entry)
    {
        if (!entry.Left.Any(p => p > 0)) return [];
        var parts = Components(entry.Original).Select((part,i) =>
            part with { RemainingPercent=entry.Left[i] }).ToArray();
        var breakdown = new LeftoverBreakdown(parts);
        return parts.Select(p => breakdown.ComponentWeight(p) is decimal grams
            ? decimal.Round(grams,1,MidpointRounding.AwayFromZero) : (decimal?)null).ToArray();
    }

    private static FoodConflict[] Evidence(string profile, ExpoResult r) =>
        ExpoSafety.Conflicts(profile, r.SourceName ?? r.Name, r.SourceIngredients ?? string.Join("、",r.Ingredients));

    internal static async Task<ExpoResult> CompareAsync(ExpoResult original, string profile, CancellationToken ct)
    {
        var matches=Evidence(profile,original);
        var result=original with { Alerts=ExpoSafety.Alerts(matches), ReportConflicts=matches };
        var text=await BuildAsync(result,profile,ct);
        return result with {Summary=text.Brief,Detail=text.Detail};
    }

    private static NutritionTargetDto? Target(string profile) =>
        profile.Split(',').Contains("bp") ? new() { Sodium = 2000m } : null;

    internal static async Task<Day> AnalyzeAsync(Entry[] entries, string profile, bool daily, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var rules=ExpoSafety.Selected(profile);
        var settings=rules.Where(r=>r.Kind is "allergy" or "restriction").DistinctBy(r=>r.Subject)
            .Select(r=>new UserDietRestrictionDto { RestrictionType=r.Kind=="allergy"?"過敏原":"飲食禁忌", RestrictionName=r.Subject });
        var conditions=rules.Where(r=>r.Kind=="condition").Select(r=>new UserDiseaseResponseDto {CatName=r.Subject});
        var medicines=rules.Where(r=>r.Kind=="medication").Select(r=>r.Subject).Distinct();
        var rows = entries.Select(Row).ToArray();
        var request=NutritionJobContextPolicy.Create(daily?"daily_analysis":"meal_analysis",DateTime.Today,null,Target(profile),
            conditions, settings, rows, localMode:true, selectedMedications:medicines);
        var matches=entries.Select((e,i)=>Evidence(profile,e.Original).Select(m=>m with
            {LogId=rows[i].LogId, MealName=e.Original.Name, MealType=e.Meal}).ToArray()).ToArray();
        request.FoodConflicts=matches.SelectMany(m=>m).OrderByDescending(m=>m.Severity).ToArray();
        var local=await LocalMealReport.BuildAsync(request,Ranker,ct);
        ct.ThrowIfCancellationRequested();
        if (LocalNutritionJobPolicy.ValidateResult(local) is not null)
            throw new InvalidDataException("報告未通過本機檢查。");
        var final=FoodSafetyWorkflow.Apply(request,local);
        var brief=NutritionReportMarkup.Summary(final.SummaryText);
        if(string.IsNullOrWhiteSpace(brief))throw new InvalidDataException("摘要空白。");
        var body=FoodSafetyReportText.Clean(final.ReportText);
        var items=entries.Select((e,i)=>(object)new {e.Id,e.Meal,e.Left,e.Original.Name,e.Original.Portions,
            nutrients=Net(rows[i]),original=e.Original.Nutrients,alerts=ExpoSafety.Alerts(matches[i]),
            perFood=PerFood(e.Original,Net(rows[i]),e.Left),
            remaining=rows[i].IsLeftover is true ? new ExpoNutrients(rows[i].DeductedCalories,rows[i].DeductedProtein,
                rows[i].DeductedCarbs,rows[i].DeductedFat,rows[i].DeductedSodium,rows[i].DeductedFiber) : null,
            leftover=rows[i].LeftoverWeight,grams=e.Original.WeightG,remainingGrams=RemainingGrams(e)}).ToArray();
        return new(Sum(rows.Select(Net)),TaiwanFoodDisplay.Text(brief),PlainReport(TaiwanFoodDisplay.Text(body)),items);
    }

    // Kitchen quantities for demonstration only. Never assign these to a food
    // photo, a personal goal or an intake log. Never introduce an unscreened
    // ingredient: each amount is paired by position with the approved card.
    private sealed record Measure(int Amount, string Unit);

    private static Measure[]? PrepList(RecipeCard card)
    {
        var porridge = card.Title.EndsWith("粥", StringComparison.Ordinal);
        var bundle = card.Title.EndsWith("飯糰", StringComparison.Ordinal);
        var list = new List<Measure>();
        foreach (var item in card.Ingredients)
        {
            Measure? measure = item switch
            {
                "白飯" => new(porridge ? 80 : bundle ? 120 : 150, "公克（熟）"),
                "米粉" => new(60, "公克（乾）"),
                "麵條" => new(75, "公克（乾）"),
                "地瓜" => new(card.Ingredients.Count > 2 ? 180 : 130, "公克"),
                "南瓜" => new(80, "公克"),
                "雞胸肉" => new(porridge ? 50 : 90, "公克"),
                "鮭魚" or "板豆腐" => new(100, "公克"),
                "雞蛋" => new(bundle ? 1 : 2, "顆"),
                "無糖豆漿" => new(240, "毫升"),
                "番茄" => new(1, "顆"),
                "玉米" or "洋蔥" => new(50, "公克"),
                "高麗菜" => new(porridge || bundle ? 40 : 90, "公克"),
                "小白菜" or "青江菜" or "花椰菜" => new(100, "公克"),
                "香菇" => new(2, "朵（新鮮）"),
                "紅蘿蔔" => new(30, "公克"),
                "青蔥" => new(1, "支"),
                _ => null
            };
            if (measure is null) return null;
            list.Add(measure);
        }
        return list.ToArray();
    }

    // These references are for kitchen weights, not cooked weights from a photo.
    // TFDA data.gov.tw/dataset/8543 and USDA FoodData Central SR Legacy, per 100 g.
    // Share exact matches with the diary. No fuzzy matching of new recipe items.
    private static FoodNutritionReference? KitchenReference(string item) => item switch
    {
        "雞胸肉" => new("USDA 171077 去皮去骨生雞胸", new(120,22.5m,0,2.62m,45,0)),
        "鮭魚" => new("USDA 175167 生大西洋鮭魚", new(208,20.42m,0,13.42m,59,0)),
        "米粉" => new("食藥署 R1100301 乾細米粉", new(355,.4m,87.2m,.6m,197,1)),
        "麵條" => new("食藥署 R2000101 乾麵條", new(350,11.6m,72.5m,1.5m,362,1.6m)),
        "雞蛋" => new("食藥署 K01001 雞蛋平均值", new(135,12.7m,1.6m,8.9m,138,0)),
        "南瓜" => new("食藥署 E6300102 台灣南瓜", new(49,1.7m,11.1m,.2m,1,1.4m)),
        "番茄" => new("食藥署 E7400101 牛番茄", new(19,.7m,4,.1m,2,1)),
        "小白菜" => new("食藥署 E3200603 小白菜", new(13,1.1m,2.2m,.2m,125,1.2m)),
        "花椰菜" => new("食藥署 E5800402 綠花椰菜", new(38,3.4m,6.5m,.4m,13,2.8m)),
        "白飯" or "地瓜" or "無糖豆漿" or "高麗菜" => FoodNutritionReference.Find(item),
        "青江菜" or "香菇" or "紅蘿蔔" or "青蔥" or "板豆腐" or "洋蔥" or "玉米" =>
            MixedMealNutritionReference.FindComponent(item),
        _ => null
    };

    private static object? TryPortions(RecipeCard card, Measure[]? measures, ExpoNutrients? recorded)
    {
        if (measures is null || measures.Length != card.Ingredients.Count) return null;
        var parts = new List<(int Grams, FoodNutritionReference Ref, string Source)>();
        for (var i = 0; i < measures.Length; i++)
        {
            var item = card.Ingredients[i];
            var reference = KitchenReference(item);
            if (reference is null) return null;
            // Example edible weights for household measures. Display them so
            // that users can see the assumptions, including 1 ml ≈ 1 g soy milk.
            var grams = measures[i].Amount * (item switch
            {
                "雞蛋" => 50, "番茄" => 150, "香菇" => 15, "青蔥" => 10, _ => 1
            });
            var source = reference.Source + (item == "無糖豆漿" ? "（修正熱量）" : "");
            parts.Add((grams, reference, source));
        }
        // Household recipe portions are exact multiples. Keep the scale and
        // totals in decimal until the UI renders them. Rounding every ingredient
        // separately made two half servings differ from one full serving.
        if (parts.Any(p => p.Grams is <= 0 or > 1500)) return null;
        var serving = Sum(parts.Select(p =>
        {
            var n = p.Ref.Per100Grams;
            var scale = p.Grams / 100m;
            return new ExpoNutrients(n.Calories * scale, n.Protein * scale, n.Carbs * scale,
                n.Fat * scale, n.Sodium * scale, n.Fiber * scale);
        }));
        ExpoNutrients Estimate(decimal factor) => new(serving.Kcal * factor, serving.Protein * factor,
            serving.Carbs * factor, serving.Fat * factor, serving.Sodium * factor, serving.Fiber * factor);
        var portions = new[] { .5m, 1m, 1.5m, 2m }.Select(factor =>
        {
            var nutrients = Estimate(factor);
            // Reuse the recorded net totals without ever changing them.
            var projected = recorded == null ? null : Sum([recorded, nutrients]);
            return new { factor, nutrients, projected };
        }).ToArray();
        return new { portions, inputs = parts.Select(p => new { grams=p.Grams, source=p.Source }).ToArray() };
    }

    internal static object Recipes(string profile, string meal, string source, Entry[] entries)
    {
        if (!MealType(meal) || source is not ("eat_out" or "self_cook" or "convenience_store"))
            throw new ArgumentException("無效的餐別或取得方式。");
        var rules=ExpoSafety.Selected(profile);
        var totals=Sum(entries.Select(Row).Select(Net));
        string[] Subjects(string kind)=>rules.Where(r=>r.Kind==kind).Select(r=>r.Subject).Distinct().ToArray();
        NutritionWorkflowRequest RequestFor(string mode) => new()
        {
            AnalysisScope="recipe",WorkflowRoute="healthy_recipes",MealType=meal,MealSource=mode,
            ExcludedFoodTerms=rules.Select(r=>r.Terms).ToArray(),
            ContextJson=JsonSerializer.Serialize(new {allergens=Subjects("allergy"),diseases=Subjects("condition"),
                restrictions=Subjects("restriction"),actuals=new{totals.Sodium}}),
            TargetSodiumMg=Target(profile)?.Sodium
        };
        static NutritionWorkflowResult Screen(NutritionWorkflowRequest request) =>
            FoodSafetyWorkflow.Apply(request,LocalHealthyRecipes.Browse(request));
        var safe=Screen(RequestFor(source));
        // Screen the cooking instructions independently. Never attach instructions from
        // an unrestricted catalogue to the selected guest's card.
        var home=source=="self_cook" ? null : Screen(RequestFor("self_cook"));
        string[] Display(IEnumerable<string> labels)=>labels.Select(f=>TaiwanFoodDisplay.Text(f)).ToArray();
        var cards=safe.RecipeCards.Where(c=>c.Ingredients.Count>0).Select(c=>
        {
            var recipe=home?.RecipeCards.FirstOrDefault(x=>x.Title==c.Title
                && x.Ingredients.SequenceEqual(c.Ingredients,StringComparer.Ordinal));
            var measures=source=="self_cook" || recipe is not null ? PrepList(c) : null;
            return new {title=TaiwanFoodDisplay.Text(c.Title), ingredients=Display(c.Ingredients),
                steps=Display(c.Steps), cooking=recipe is null ? null : Display(recipe.Steps),
                measures, trial=TryPortions(c, measures, entries.Length==0 ? null : totals)};
        }).ToArray();
        return new {title=safe.SummaryText,cards,note=safe.RecipeNote,recorded=entries.Length};
    }

    // The phone renders textContent only. Keep source names and never turn any uploaded label into a link.
    private static string PlainReport(string source)
    {
        var text = Regex.Replace(source, @"\[([^\]\n]+)\]\([^)]+\)", "$1", RegexOptions.NonBacktracking);
        return string.Join('\n', text.Replace("**", "", StringComparison.Ordinal).Split('\n')
            .Select(line => line.StartsWith("### ", StringComparison.Ordinal) ? line[4..] :
                line.StartsWith("- ", StringComparison.Ordinal) ? "• " + line[2..] : line));
    }
}
