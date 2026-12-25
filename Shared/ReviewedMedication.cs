using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HSN.FoodSafety;

// A shared monograph may describe two foods, or a public advisory several ingredients.
// The rule identity and the food pair, not a URL alone, identify the applicable passage.
internal sealed record ReviewedMedication(string Id, string Subject, string Food, string OldUrl,
    string Url, string Title, string Digest, string Section)
{
    private static readonly Lazy<IReadOnlyDictionary<string, ReviewedMedication>> Index = new(Load);
    internal static IReadOnlyDictionary<string, ReviewedMedication> All => Index.Value;

    internal bool Applies(string subject, string food, string from) =>
        Subject == subject && Food == food && (OldUrl == from || Url == from);

    internal static FoodSafetyRule Resolve(FoodSafetyRule rule) =>
        rule.Kind == "medication" && All.TryGetValue(rule.Id, out var entry)
        && entry.Applies(rule.Subject, rule.Food, rule.SourceUrl)
            ? rule with { SourceUrl = entry.Url, SourceTitle = entry.Title }
            : rule;

    private static IReadOnlyDictionary<string, ReviewedMedication> Load()
    {
        using var stream = typeof(ReviewedMedication).Assembly.GetManifestResourceStream("HSN.C235.RuleBriefs.json")
            ?? throw new InvalidDataException("Missing medication references");
        using var json = JsonDocument.Parse(stream);
        var result = new Dictionary<string, ReviewedMedication>(StringComparer.Ordinal);
        foreach (var row in json.RootElement.EnumerateArray())
        {
            string Read(string key) => row.GetProperty(key).GetString() is { Length: > 0 } value
                ? value : throw new InvalidDataException(key);
            var url = new Uri(Read("url"), UriKind.Absolute);
            var text = Read("content").Trim();
            var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            var r = new ReviewedMedication(Read("rule_id"), Read("display"), Read("food_name"), Read("sql_url"),
                Read("url"), Read("title"), sha, Read("section"));
            if (!r.Id.StartsWith("med-", StringComparison.Ordinal) || sha != Read("sha256")
                || !text.StartsWith(r.Title + "。", StringComparison.Ordinal)
                || !text.EndsWith("來源 " + r.Url, StringComparison.Ordinal)
                || !r.Subject.Contains("（" + Read("ingredient") + "）", StringComparison.Ordinal)
                || !r.Title.Contains("｜" + Read("ingredient") + " ", StringComparison.Ordinal)
                || !text.Contains(r.Section, StringComparison.Ordinal) || r.Title != Read("document_name")
                || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length > 0
                || url.Host is not ("dailymed.nlm.nih.gov" or "www.dailymed.nlm.nih.gov" or "www.accessdata.fda.gov"
                    or "www.fda.gov.tw" or "assets.hpra.ie" or "www.hch.gov.tw" or "www.medsafe.govt.nz"
                    or "www.nhs.uk" or "www.csh.org.tw" or "www.vghtpe.gov.tw" or "apps.medicines.org.au"
                    or "www.cuh.nhs.uk") || !result.TryAdd(r.Id, r))
                throw new InvalidDataException("Invalid medication reference " + r.Id);
        }
        return result;
    }
}
