using System.Text.RegularExpressions;

namespace WEB_HSN.Services.Hsn;

/// <summary>餐點顯示用語。營養、剩食與交互作用仍依原始食材鍵比對。</summary>
public static class TaiwanFoodDisplay
{
    // Only unambiguous food terms. Do not globally replace e.g. 土豆 (花生) or 菜花 (韭菜花).
    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["青花菜"] = "花椰菜", ["西蘭花"] = "花椰菜", ["西兰花"] = "花椰菜",
        ["三文魚"] = "鮭魚", ["三文鱼"] = "鮭魚", ["鲑鱼"] = "鮭魚",
        ["胡蘿蔔"] = "紅蘿蔔", ["胡萝卜"] = "紅蘿蔔",
        ["西紅柿"] = "番茄", ["西红柿"] = "番茄",
        ["牛油果"] = "酪梨", ["马铃薯"] = "馬鈴薯"
    };

    // Match full colour-qualified names first so changing 花椰菜 to 白花椰菜 is a real edit.
    private static readonly Regex Terms = new(
        @"https?://[^\s)）<>]+|" + string.Join("|", Labels.Keys.Concat(Labels.Values)
            .Concat(["綠花椰菜", "白花椰菜", "綠色花椰菜", "白色花椰菜", "新西蘭花", "新西兰花"])
            .Distinct(StringComparer.Ordinal).OrderByDescending(term => term.Length).Select(Regex.Escape)),
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly Regex Separators = new(@"([、,，｜|;；\r\n]+)", RegexOptions.NonBacktracking);

    public static string Text(string? source) =>
        string.IsNullOrEmpty(source) ? "" : Terms.Replace(source, match => Labels.GetValueOrDefault(match.Value, match.Value));

    /// <summary>Restore only occurrences supplied by the original meal. Never guess a key for a new ingredient.</summary>
    public static string Restore(string? source, string? edited)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(edited)) return edited ?? "";
        var display = Text(source);
        if (display == edited) return source;
        if (display == source) return edited;

        // Reserve unchanged whole items first. 蒸青花菜 and 烤花椰菜 can otherwise
        // exchange keys after a deletion or reorder. Keep the user's separators and spacing.
        var before = Separators.Split(source);
        var after = Separators.Split(edited);
        var matched = new bool[after.Length];
        var byItem = Enumerable.Range(0, before.Length).Where(i => i % 2 == 0)
            .GroupBy(i => Text(before[i].Trim()), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => new Queue<int>(group), StringComparer.Ordinal);
        for (var i = 0; i < after.Length; i += 2)
        {
            var item = after[i].Trim();
            if (item.Length == 0 || !byItem.TryGetValue(item, out var indices) || !indices.TryDequeue(out var index)) continue;
            after[i] = after[i].Replace(item, before[index].Trim(), StringComparison.Ordinal);
            before[index] = "";
            matched[i] = true;
        }

        // A changed dish name or ingredient may still contain unchanged food terms.
        var originals = Terms.Matches(string.Concat(before))
            .GroupBy(match => Labels.GetValueOrDefault(match.Value, match.Value), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => new Queue<string>(group.Select(match => match.Value)), StringComparer.Ordinal);
        for (var i = 0; i < after.Length; i += 2)
            if (!matched[i])
                after[i] = Terms.Replace(after[i], match =>
                    originals.TryGetValue(match.Value, out var queue) && queue.TryDequeue(out var original) ? original : match.Value);
        return string.Concat(after);
    }
}
