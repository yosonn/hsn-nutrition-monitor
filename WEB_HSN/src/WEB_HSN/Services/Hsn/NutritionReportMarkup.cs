using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Components;

namespace WEB_HSN.Services.Hsn;

public static class NutritionReportMarkup
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().UsePipeTables().Build();

    public static MarkupString Render(string? text)
    {
        var document = Markdown.Parse(HSN.FoodSafety.FoodSafetyReportText.Clean(text), Pipeline);
        // Localise only visible prose. Link targets and source titles stay verbatim.
        foreach (var literal in document.Descendants<LiteralInline>())
        {
            if (literal.Parent is LinkInline) continue;
            var original = literal.Content.ToString();
            var display = TaiwanFoodDisplay.Text(original);
            if (display != original) literal.Content = new Markdig.Helpers.StringSlice(display);
        }
        foreach (var link in document.Descendants<LinkInline>())
        {
            link.GetDynamicUrl = null;
            if (link.IsImage || !Permitted(link.Url)) link.Url = "#";
            link.IsImage = false;
        }
        foreach (var link in document.Descendants<AutolinkInline>())
        {
            if (!Permitted(link.Url)) { link.Url = "#"; link.IsEmail = false; }
        }
        return (MarkupString)Markdown.ToHtml(document, Pipeline);
    }

    public static string? Summary(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        var text = Markdown.ToPlainText(HSN.FoodSafety.FoodSafetyReportText.Clean(source), Pipeline).Trim();
        if (text.Length == 0) return null;
        var oneLine = Regex.Replace(TaiwanFoodDisplay.Text(text), @"\s+", " ");
        var sentences = Regex.Matches(oneLine, @"[^。！？]+[。！？]?").Take(2).Select(match => match.Value.Trim());
        var summary = string.Join(" ", sentences);
        return summary.Length <= 150 ? summary : summary[..149] + "…";
    }

    private static bool Permitted(string? url) => url is not null &&
        ((url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) && !url.Contains('\\')) ||
          (Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == Uri.UriSchemeHttps && parsed.UserInfo.Length == 0));
}
