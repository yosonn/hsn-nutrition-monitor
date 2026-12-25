using HSN.Leftovers;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length > 1 || (args.Length == 1 && !IsPercent(args[0])))
{
    Console.Error.WriteLine("請傳入白飯剩下的百分比，例如 25，範圍 0 到 100。");
    return 2;
}

var riceLeft = args.Length == 0 ? 25m : decimal.Parse(args[0]);
var rice = new LeftoverAmounts(200, 280, 5, 62, 1, 4, 1);
var chicken = new LeftoverAmounts(100, 220, 25, 0, 13, 396, 0);
var original = new LeftoverAmounts(300, 500, 30, 62, 14, 400, 1);

LeftoverAmounts Calculate(decimal percent) =>
    new LeftoverBreakdown([
        new LeftoverComponentDto("白飯", percent, rice),
        new LeftoverComponentDto("雞腿", 0m, chicken)
    ]).Totals(original);

var remaining = Calculate(riceLeft);
Console.WriteLine($"模擬餐點｜雞腿吃完，白飯剩 {riceLeft}%");
Console.WriteLine("項目              餐前      剩食      攝取");
Print("重量 g    ", original.Weight, remaining.Weight);
Print("熱量 kcal ", original.Calories, remaining.Calories);
Print("蛋白質 g  ", original.Protein, remaining.Protein);
Print("碳水 g    ", original.Carbs, remaining.Carbs);
Print("脂肪 g    ", original.Fat, remaining.Fat);
Print("鈉 mg     ", original.Sodium, remaining.Sodium);
Print("纖維 g    ", original.Fiber, remaining.Fiber);

if (Calculate(0).Calories != 0 || Calculate(100).Calories != 280 ||
    Calculate(25) != new LeftoverAmounts(50, 70, 1.25m, 15.5m, .25m, 1, .25m) ||
    new LeftoverBreakdown([new LeftoverComponentDto("未確認", null, rice)]).Totals(rice).Calories != null)
    throw new InvalidOperationException("剩食範例結果與預期不符。");
return 0;

static bool IsPercent(string value) =>
    decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
        out var number) && number >= 0 && number <= 100;

static void Print(string name, decimal? before, decimal? left)
{
    static string Format(decimal? n) => n?.ToString("0.##") ?? "未知";
    Console.WriteLine($"{name}{Format(before),10}{Format(left),10}{Format(before - left),10}");
}

