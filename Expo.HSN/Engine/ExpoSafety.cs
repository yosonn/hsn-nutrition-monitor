using System.Text.Json;
using System.Text.RegularExpressions;
using HSN.FoodSafety;
using WEB_HSN.Services.Hsn;

namespace Expo.HSN.Engine;

/// <summary>Allow-listed, simulated cases. No profile lookup or visitor-supplied clinical text.</summary>
internal static class ExpoSafety
{
    internal sealed record Choice(string Id, string Name, string Group, params string[] RuleIds);

    internal static readonly Choice[] Choices =
    [
        new("general", "一般飲食", "飲食"),
        new("egg", "雞蛋過敏", "過敏原", "allergy-egg"),
        new("fish", "魚類", "過敏原", "allergy-fish"),
        new("soy", "大豆", "過敏原", "allergy-soy"),
        new("milk", "乳製品", "過敏原", "allergy-milk"),
        new("peanut", "花生", "過敏原", "allergy-peanut"),
        new("shell", "蝦蟹", "過敏原", "allergy-shell"),
        new("gluten", "含麩質穀物", "過敏原", "allergy-gluten"),
        new("vegetarian", "蛋奶素", "飲食", "diet-lactoovo-beef", "diet-lactoovo-pork", "diet-lactoovo-poultry",
            "diet-lactoovo-othermeat", "diet-lactoovo-fish", "diet-lactoovo-shell", "diet-lactoovo-mollusk", "diet-lactoovo-organs"),
        new("beef", "不吃牛肉", "飲食", "diet-beef-beef"),
        new("pork", "不吃豬肉", "飲食", "diet-pork-pork"),
        new("bp", "高血壓", "健康情境", "condition-hypertension-salty"),
        new("sugar", "高血糖", "健康情境", "condition-hyperglycemia-sweet"),
        new("simvastatin", "降血脂藥 Simvastatin", "用藥情境", "med-simvastatin-grapefruit","med-simvastatin-pomelo")
    ];

    private static readonly Dictionary<string, FoodSafetyRule> Rules = ReadDemoRules();

    internal static bool Valid(string profile)
    {
        if (profile.Length is 0 or > 160) return false;
        var ids = profile.Split(',');
        return ids.Length <= Choices.Length && (ids.Length == 1 || !ids.Contains("general"))
            && ids.Distinct(StringComparer.Ordinal).Count() == ids.Length && ids.All(id => Choices.Any(x => x.Id == id));
    }

    internal static FoodSafetyRule[] Selected(string profile)
    {
        if (!Valid(profile)) throw new ArgumentOutOfRangeException(nameof(profile));
        var choices = profile.Split(',');
        return Choices.Where(x => choices.Contains(x.Id)).SelectMany(c => c.RuleIds)
            .Select(id => Rules[id]).DistinctBy(r => r.Id).ToArray();
    }

    public static FoodConflict[] Conflicts(string profile, string name, string ingredients) =>
        FoodSafetyMatcher.Check(Selected(profile), FoodSafetyMatcher.FoodLabels(name, ingredients))
            .Select(c => c with { MealName = name }).ToArray();

    // Hypothetical reminders use the same matcher as the live setting. They
    // are never passed to the diary, meal text, desktop pickup or recipe filter.
    internal static ExpoScenario[] Examples(string name, string ingredients)
    {
        var matches = FoodSafetyMatcher.Check(Rules.Values, FoodSafetyMatcher.FoodLabels(name, ingredients));
        if (matches.Count == 0) return [];
        return Choices.Where(c => c.RuleIds.Length > 0)
            .Select(c => new ExpoScenario(c.Id, Alerts(matches.Where(m =>
                c.RuleIds.Contains(m.RuleId, StringComparer.Ordinal)).ToArray())))
            .Where(s => s.Alerts.Length > 0)
            .OrderByDescending(s => s.Alerts.Max(a => a.Level)).ToArray();
    }

    public static ExpoAlert[] Check(string profile, string name, string ingredients) => Alerts(Conflicts(profile, name, ingredients));

    public static ExpoAlert[] Alerts(FoodConflict[] matches) => matches
        .OrderByDescending(c => c.Severity).GroupBy(c => (c.Kind, c.Subject, c.Severity, c.Advice))
        .Select(group =>
        {
            var match = group.First();
            var labels = string.Join("、", group.Select(c => TaiwanFoodDisplay.Text(c.MatchedTerm.TrimStart('='))).Distinct());
            var title = match.Kind switch
            {
                "allergy" => match.Subject + "過敏警示",
                "medication" => "用藥提醒 · " + match.Subject,
                _ => match.Subject + "提醒"
            };
            var advice = match.Kind switch
            {
                "allergy" when match.Food.EndsWith("外皮", StringComparison.Ordinal) => "外皮可能含小麥麵粉。未確認配方前請勿食用。",
                "allergy" when match.Subject == "蛋" => "可能含蛋。對蛋過敏者請勿食用含蛋餐點。",
                "allergy" => "可能含" + match.Subject + "。對此過敏者請勿食用。",
                "restriction" => "與" + match.Subject + "設定衝突。" + match.Advice,
                _ => match.Impact + match.Advice
            };
            return new ExpoAlert(title, $"辨識到「{labels}」，{advice}")
            {
                Source = match.Kind == "restriction" ? "體驗飲食設定" : match.SourceTitle,
                SourceUrl = match.SourceUrl.StartsWith("https://", StringComparison.Ordinal) ? match.SourceUrl : null,
                Level = match.Severity
            };
        }).ToArray();

    private static Dictionary<string, FoodSafetyRule> ReadDemoRules()
    {
        using var stream = typeof(ExpoSafety).Assembly.GetManifestResourceStream("Expo.FoodSafety.Seed")
            ?? throw new InvalidDataException("缺少展示用飲食規則。");
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        var groups = Regex.Matches(source, @"(?m)^\s*\(N'([a-z]+)', N'([^']+)', N'(\[[^']+\])'\)")
            .ToDictionary(m => m.Groups[1].Value, m => (Name: m.Groups[2].Value, Json: m.Groups[3].Value));
        var required = Choices.SelectMany(x => x.RuleIds).ToHashSet(StringComparer.Ordinal);
        var rows = Regex.Matches(source,
            @"(?m)^\s*\(N'([a-z0-9-]+)', N'(allergy|restriction|condition|medication)', N'([^']+)', N'([a-z]+)', (\d), N'([^']+)', N'([^']+)', N'([^']+)', N'([^']+)', N'([^']+)'\)");
        var rules = rows.Where(row => required.Contains(row.Groups[1].Value)).Select(row =>
        {
            var f = row.Groups;
            var group = groups[f[4].Value];
            var terms = JsonSerializer.Deserialize<string[]>(group.Json);
            if (terms is not { Length: > 0 } || terms.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("展示用食材清單不完整。");
            return new FoodSafetyRule(f[1].Value, f[2].Value, f[3].Value, group.Name, terms,
                int.Parse(f[5].Value), f[6].Value, f[7].Value, f[8].Value, f[9].Value, f[10].Value);
        }).ToDictionary(r => r.Id, StringComparer.Ordinal);
        if (!required.SetEquals(rules.Keys))
            throw new InvalidDataException("展示用飲食規則不完整。");
        return rules;
    }
}
