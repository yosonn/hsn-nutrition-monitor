using API_HSN.Services;
using HSN.FoodSafety;

namespace API_HSN.Dtos;

public sealed class AiJobEnqueueRequestDto
{
    public string JobType { get; set; } = "";
    public string? EntityId { get; set; }
    public string InputJson { get; set; } = "{}";
    public string InputVersion { get; set; } = "1.0";
    public string? PersonalizationFingerprint { get; set; }
    public long? ExpectedContextVersion { get; set; }
    public bool ReuseCurrentAnalysis { get; set; }
    public int MaxAttempts { get; set; } = 3;
}

public sealed class AiJobListRequestDto
{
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

public sealed class AiJobWorkerClaimRequestDto
{
    public string WorkerId { get; set; } = "";
    public int LeaseSeconds { get; set; } = 120;
    public IReadOnlyList<string> SupportedJobTypes { get; set; } = [];
}

public sealed class AiJobLeaseRequestDto
{
    public Guid JobId { get; set; }
    public string WorkerId { get; set; } = "";
    public int Attempt { get; set; }
    public int LeaseSeconds { get; set; } = 120;
}

public sealed class AiJobCompleteRequestDto
{
    public Guid JobId { get; set; }
    public string WorkerId { get; set; } = "";
    public int Attempt { get; set; }
    public string ResultJson { get; set; } = "{}";
}

public sealed class AiJobFailRequestDto
{
    public Guid JobId { get; set; }
    public string WorkerId { get; set; } = "";
    public int Attempt { get; set; }
    public bool Retryable { get; set; } = true;
    public string ErrorCode { get; set; } = "worker_error";
    public string ErrorMessage { get; set; } = "AI job failed";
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

public sealed class AiJobDto
{
    public Guid JobId { get; init; }
    public int OwnerUserId { get; init; }
    public string JobType { get; init; } = "";
    public string? EntityId { get; init; }
    public string InputJson { get; init; } = "{}";
    public string InputVersion { get; init; } = "1.0";
    public string? PersonalizationFingerprint { get; init; }
    public string Status { get; init; } = JobStatePolicy.Queued;
    public int AttemptCount { get; init; }
    public int MaxAttempts { get; init; }
    public DateTime AvailableAt { get; init; }
    public string? LeasedBy { get; init; }
    public DateTime? LeaseExpiresAt { get; init; }
    public string? ResultJson { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public DateTime? StartedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
}
