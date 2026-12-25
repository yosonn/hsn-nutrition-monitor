using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using API_HSN_DDM.Contracts;
using HSN.FoodSafety;

namespace API_HSN_DDM.Services;

internal static class DifyReportEvidence
{
    private const string GrapefruitGuide = "https://www.fda.gov/consumers/consumer-updates/grapefruit-juice-and-some-drugs-dont-mix";
    private sealed record Brief(string Title, string Text, string Sha256, string? Ingredient);
    private static readonly Lazy<Dictionary<string, Brief>> Reviewed = new(LoadCatalog);
    private static Dictionary<string, Brief> Catalog
    {
        get
        {
            try { return Reviewed.Value; }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or InvalidOperationException
                or KeyNotFoundException or ArgumentException)
            {
                throw new DifyWorkflowException(DifyWorkflowFailure.Unavailable, "已審核的知識庫清單無法載入", ex);
            }
        }
    }

    private static string Digest(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static Dictionary<string, Brief> LoadCatalog()
    {
        using var stream = typeof(DifyReportEvidence).Assembly.GetManifestResourceStream("HSN.C235.ApprovedBriefs.json")
            ?? throw new InvalidDataException("Missing reviewed Dify briefs");
        using var json = JsonDocument.Parse(stream);
        var catalog = new Dictionary<string, Brief>(StringComparer.Ordinal);
        foreach (var row in json.RootElement.EnumerateArray())
        {
            var url = row.GetProperty("url").GetString() ?? throw new InvalidDataException();
            var content = row.GetProperty("content").GetString()?.Trim() ?? throw new InvalidDataException();
            var ingredient = row.TryGetProperty("ingredient", out var name) ? name.GetString() : null;
            var hash = Digest(content);
            if (!(url == KidneyDietReference.Url || url == GrapefruitGuide || IsOfficialLabel(url))
                || !content.EndsWith(" " + url, StringComparison.Ordinal)
                || (ingredient is not null && !MentionsActiveIngredient(content[..^url.Length], ingredient))
                || !hash.Equals(row.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid reviewed Dify brief");
            catalog.Add(url, new Brief(row.GetProperty("title").GetString() ?? throw new InvalidDataException(),
                content[..^url.Length], hash, ingredient));
        }
        return catalog;
    }

    internal static string[] RequestedSources(NutritionWorkflowRequest request)
    {
        var sources = new HashSet<string>(StringComparer.Ordinal);
        if (Catalog.ContainsKey(KidneyDietReference.Url) && KidneyDietReference.Applies(request.UserDisease))
            sources.Add(KidneyDietReference.Url);
        foreach (var conflict in (request.FoodConflicts ?? []).Where(c => c.Kind == "medication"))
        {
            if (ReviewedMedication.All.TryGetValue(conflict.RuleId, out var entry))
            {
                if (entry.Applies(conflict.Subject, conflict.Food, conflict.SourceUrl)) sources.Add(entry.Id);
                continue;
            }
            if (IsOfficialLabel(conflict.SourceUrl) && Catalog.TryGetValue(conflict.SourceUrl, out var label)
                && MentionsActiveIngredient(label.Ingredient ?? label.Text, conflict.Subject)) sources.Add(conflict.SourceUrl);
            if ((conflict.Food.Contains("葡萄柚", StringComparison.Ordinal) || conflict.Food.Equals("grapefruit", StringComparison.OrdinalIgnoreCase)) &&
                Catalog.TryGetValue(GrapefruitGuide, out var guide) && MentionsActiveIngredient(guide.Text, conflict.Subject))
                sources.Add(GrapefruitGuide);
        }
        return sources.Order(StringComparer.Ordinal).ToArray();
    }

    internal static NutritionWorkflowResult Attach(NutritionWorkflowRequest request, NutritionWorkflowResult local,
        NutritionWorkflowResult candidate)
    {
        // The job owns its targets and food conflicts. Retrieval can add sources but cannot change those decisions.
        var sources = new List<JsonElement>();
        var requested = RequestedSources(request).ToHashSet(StringComparer.Ordinal);
        var included = new HashSet<string>(StringComparer.Ordinal);
        var additional = new List<string>();
        foreach (var hit in candidate.RagEvidence)
        {
            if (hit.ValueKind != JsonValueKind.Object || !hit.TryGetProperty("metadata", out var meta)
                || meta.ValueKind != JsonValueKind.Object || !hit.TryGetProperty("content", out var content)
                || content.ValueKind != JsonValueKind.String || !meta.TryGetProperty("document_id", out var doc)
                || doc.ValueKind != JsonValueKind.String || !Guid.TryParse(doc.GetString(), out var documentId) || documentId == Guid.Empty
                || !meta.TryGetProperty("segment_id", out var segment) || segment.ValueKind != JsonValueKind.String
                || !Guid.TryParse(segment.GetString(), out var segmentId) || segmentId == Guid.Empty) continue;
            var snippet = content.GetString()!.Trim();
            var url = snippet[(snippet.LastIndexOf(' ') + 1)..];
            var digest = Digest(snippet);
            var entry = requested.Select(key => ReviewedMedication.All.GetValueOrDefault(key))
                .FirstOrDefault(r => r?.Digest == digest && r.Url == url);
            var key = entry?.Id ?? url;
            var brief = entry is null ? Catalog.GetValueOrDefault(url)
                : new Brief(entry.Title, snippet, entry.Digest, entry.Subject);
            if (brief is null || !requested.Contains(key) || digest != brief.Sha256 || !included.Add(key)) continue;
            var title = brief.Title;
            if (!(local.ReportText ?? "").Contains($"]({url})", StringComparison.Ordinal)
                && !(request.FoodConflicts ?? []).Any(conflict => conflict.SourceUrl == url))
                additional.Add($"[{title}]({url})");
            sources.Add(JsonSerializer.SerializeToElement(new { url, title, rule_id = entry?.Id, section = entry?.Section, sha256 = brief.Sha256, document_id = documentId, segment_id = segmentId }));
        }
        return local with { AnalysisMode = "dify", RunId = candidate.RunId, NutritionTotal = candidate.NutritionTotal,
            RagRequestedCount = requested.Count, RagEvidence = sources, Citations = local.Citations.Concat(sources).ToArray(),
            ReportText = additional.Count == 0 ? local.ReportText : local.ReportText + "\n\n### 參考資料\n\n" + string.Join("\n\n", additional) };
    }

    private static bool IsOfficialLabel(string source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.Host is "dailymed.nlm.nih.gov" or "www.accessdata.fda.gov";

    private static bool MentionsActiveIngredient(string text, string subject)
    {
        if (string.IsNullOrWhiteSpace(subject)) return false;
        var parts = subject.Split(['（', '）', '(', ')'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        // Never match a partial ingredient (e.g. "statin" inside "simvastatin").
        foreach (var part in parts.Where(p => p.Length > 2 && p.Any(char.IsAsciiLetter)))
        {
            for (int start = 0; start <= text.Length - part.Length;)
            {
                var at = text.IndexOf(part, start, StringComparison.OrdinalIgnoreCase);
                if (at < 0) break;
                var end = at + part.Length;
                if ((at == 0 || !char.IsAsciiLetterOrDigit(text[at - 1]))
                    && (end == text.Length || !char.IsAsciiLetterOrDigit(text[end]))) return true;
                start = end;
            }
        }
        return false;
    }
}
