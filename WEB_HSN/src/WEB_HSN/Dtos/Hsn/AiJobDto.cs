using HSN.FoodSafety;

namespace WEB_HSN.Dtos.Hsn;

public sealed record RecipeCardDto(string Title, IReadOnlyList<string> Ingredients, IReadOnlyList<string> Steps);

public sealed class AiJobDto
{
    public Dictionary<string, string>? AnalysisInputs { get; set; }
    public string? ArchivedReport { get; set; }
    public string? AnalysisMode { get; set; }
    public int? RequestedSourceCount { get; set; }
    public int? VerifiedSourceCount { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? AnalysisModeDetail => AnalysisMode != "dify" ? null : JobType switch
    {
        "healthy_recipe_recommendation" => "本機篩選食譜，Dify 排序",
        "meal_analysis" or "daily_analysis" => (RequestedSourceCount, VerifiedSourceCount) switch
        {
            (0, 0) => "本機分析，Dify 核對營養值，未查詢知識庫",
            (> 0, 0) => "本機分析，Dify 核對營養值，未取得符合的來源",
            (> 0, > 0) => $"本機分析，Dify 核對營養值與來源（{VerifiedSourceCount}/{RequestedSourceCount}）",
            _ => "本機分析，Dify 核對營養值"
        },
        _ => null
    };
    [System.Text.Json.Serialization.JsonIgnore]
    public string? AnalysisModeLabel => AnalysisMode switch
    {
        "local" => "本機分析", "dify" => "Dify 工作流", "local_fallback" => "本機備援", _ => null
    };
    public string? SummaryText { get; set; }
    public Guid JobId { get; set; }
    public string JobType { get; set; } = "";
    public string? EntityId { get; set; }
    public string Status { get; set; } = "queued";
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; }
    public DateTime AvailableAt { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorSummary { get; set; }
    public string? ReportText { get; set; }
    public IReadOnlyList<RecipeCardDto> RecipeCards { get; set; } = [];
    public string? RecipeNote { get; set; }
    public IReadOnlyList<FoodConflict> RecipeCautions { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
