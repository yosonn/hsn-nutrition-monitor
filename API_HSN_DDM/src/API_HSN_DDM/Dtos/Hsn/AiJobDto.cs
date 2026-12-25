using HSN.FoodSafety;

namespace API_HSN_DDM.Dtos.Hsn;

public sealed class AiJobEnqueueRequestDto
{
    public string JobType { get; set; } = "";
    public string? EntityId { get; set; }
    public string InputJson { get; set; } = "{}";
    public string InputVersion { get; set; } = "2.0";
    public string? PersonalizationFingerprint { get; set; }
    public long? ExpectedContextVersion { get; set; }
    public bool ReuseCurrentAnalysis { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public string? TargetDate { get; set; }
    public string? LogId { get; set; }
    public string? RecordDate { get; set; }
}

public sealed class AiJobListRequestDto
{
    public bool IncludeHistory { get; set; }
    public string? Status { get; set; }
    public string? JobType { get; set; }
    public string? EntityId { get; set; }
    public int Limit { get; set; } = 50;
    public bool MineOnly { get; set; } = true;
}

public sealed class AiJobIdRequestDto
{
    public Guid JobId { get; set; }
}

public sealed class AiJobDto
{
    public Guid JobId { get; set; }
    public int OwnerUserId { get; set; }
    public string JobType { get; set; } = "";
    public string? EntityId { get; set; }
    public string InputJson { get; set; } = "{}";
    public string InputVersion { get; set; } = "2.0";
    public string Status { get; set; } = "queued";
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; }
    public DateTime AvailableAt { get; set; }
    public string? ResultJson { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public sealed record RecipeCardDto(string Title, IReadOnlyList<string> Ingredients, IReadOnlyList<string> Steps);

public sealed class AiJobPublicDto
{
    public Dictionary<string, string>? AnalysisInputs { get; set; }
    public string? ArchivedReport { get; set; }
    public string? AnalysisMode { get; init; }
    public int? RequestedSourceCount { get; init; }
    public int? VerifiedSourceCount { get; init; }
    public string? SummaryText { get; set; }
    public Guid JobId { get; init; }
    public string JobType { get; init; } = "";
    public string? EntityId { get; init; }
    public string Status { get; init; } = "queued";
    public int AttemptCount { get; init; }
    public int MaxAttempts { get; init; }
    public DateTime AvailableAt { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorSummary { get; init; }
    public string? ReportText { get; init; }
    public IReadOnlyList<RecipeCardDto> RecipeCards { get; init; } = [];
    public string? RecipeNote { get; init; }
    public IReadOnlyList<FoodConflict> RecipeCautions { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
}

public sealed class HealthyRecipeNutritionDto
{
    public decimal? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public decimal? Sodium { get; set; }
    public decimal? Fiber { get; set; }
}

public sealed class HealthyRecipeQueueRequestDto
{
    public IReadOnlyList<string> Medications { get; set; } = [];
    public IReadOnlyList<string[]> ExcludedFoodTerms { get; set; } = [];
    public IReadOnlyList<FoodSafetyRule> RecipeNoticeRules { get; set; } = [];
    public long? ExpectedContextVersion { get; set; }
    public string MealType { get; set; } = "晚餐";
    public string SourcePreference { get; set; } = "self_cook";
    public IReadOnlyList<string> CarePlanFoods { get; set; } = [];
    public string? Gender { get; set; }
    public int? Age { get; set; }
    public decimal? Height { get; set; }
    public decimal? Weight { get; set; }
    public IReadOnlyList<string> Diseases { get; set; } = [];
    public IReadOnlyList<string> Allergens { get; set; } = [];
    public IReadOnlyList<string> Restrictions { get; set; } = [];
    public HealthyRecipeNutritionDto Targets { get; set; } = new();
    public HealthyRecipeNutritionDto Actuals { get; set; } = new();
}

public sealed class HealthyRecipeQueueOptionsDto
{
    public string MealType { get; set; } = "晚餐";
    public string SourcePreference { get; set; } = "self_cook";
    public IReadOnlyList<string> CarePlanFoods { get; set; } = [];
}
