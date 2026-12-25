using System.Text.Json.Serialization;

namespace API_HSN_DDM.Dtos.Hsn
{
    public class UserIdDto
    {
        public int UserId { get; set; }
    }

    public class EmployeeQueryDto
    {
        public string EmployeeId { get; set; } = "";
        public DateTime? TargetDate { get; set; }
    }

    public class DietLogQueryDto
    {
        public string EmployeeId { get; set; } = "";
        public DateTime? TargetDate { get; set; }
        public int? LogId { get; set; }
        public bool? IncludePhotos { get; set; }
    }

    public class RecipeIdDto
    {
        public string RecipeId { get; set; } = "";
    }

    // 對應 API_HSN GetUserProfileAsync。上游已統一輸出 PascalCase 別名，
    // 這裡不再需要 JsonPropertyName 轉換，前端 DTO 也是同一組名稱，三層一致。
    // BMI 由上游即時計算，不落資料庫。
    public class UserProfileDto
    {
        public string? Medications { get; set; }
        public string? UserName { get; set; }
        public string? Gender { get; set; }
        public DateTime? Birthday { get; set; }
        public string? ExperienceMode { get; set; }
        public decimal? Height { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BMI { get; set; }
        public decimal? BloodGlucose { get; set; }
        public string? BloodPressure { get; set; }
        public decimal? ActivityFactor { get; set; }
        public decimal? StressFactor { get; set; }
        public DateTime? RecordDate { get; set; }
    }

    // 欄位名與 API_HSN 的查詢別名、以及前端的 DietLogDetailDto 三方一致，都用 PascalCase。
    // 原本掛 [JsonPropertyName("LOG_ID")] 是配合上游直接吐資料表欄位名的舊寫法，
    // 上游改成別名後這裡若不跟著改，反序列化會全部變 null。
    public class DietLogDetailDto
    {
        public int EstimatedNutrients { get; set; }
        public bool CanEstimateNutrition { get; set; }
        public int? LogId { get; set; }
        public string? MealType { get; set; }
        public DateTime? RecordDate { get; set; }
        public string? MealName { get; set; }
        public string? Ingredients { get; set; }
        public string? Portion { get; set; }
        public string? Notes { get; set; }
        public decimal? FoodWeight { get; set; }
        public decimal? TotalCalories { get; set; }
        public decimal? Protein { get; set; }
        public decimal? Carbs { get; set; }
        public decimal? Fat { get; set; }
        public decimal? Sodium { get; set; }
        public decimal? Fiber { get; set; }
        public decimal? LeftoverWeight { get; set; }
        public decimal? Confidence { get; set; }
        public string? WarningsJson { get; set; }
        public bool? NeedsManualReview { get; set; }
        public decimal? DeductedCalories { get; set; }
        public decimal? DeductedProtein { get; set; }
        public decimal? DeductedCarbs { get; set; }
        public decimal? DeductedFat { get; set; }
        public decimal? DeductedSodium { get; set; }
        public decimal? DeductedFiber { get; set; }
        public bool? IsLeftover { get; set; }
        /// <summary>上游把 varbinary 序列化成 base64 字串後傳來，原樣轉發給前端</summary>
        public string? PhotoBase64 { get; set; }
        public string? LeftoverPhotoBase64 { get; set; }
        public string? LeftoverBreakdownJson { get; set; }
        public string? LeftoverBreakdownVersion { get; set; }
    }

    public sealed class MealNutritionInputDto
    {
        public int AnalysisId { get; set; }
        public string? MealName { get; set; }
        public string? Ingredients { get; set; }
        public decimal? FoodWeight { get; set; }
        public bool IsSodiumUncertain { get; set; }
    }

    public class DashboardSummaryDto
    {
        [JsonPropertyName("MealCount")]
        public int MealCount { get; set; }
        [JsonPropertyName("TotalCalories")]
        public decimal? TotalCalories { get; set; }
        public int CaloriesKnownCount { get; set; }
        public bool CaloriesComplete { get; set; }
    }

    public class UserResponseDto
    {
        [JsonPropertyName("UserId")]
        public int? UserId { get; set; }
        [JsonPropertyName("UserName")]
        public string? UserName { get; set; }
        [JsonPropertyName("CreatedAt")]
        public DateTime? CreatedAt { get; set; }
    }

    public class UserCreateDto
    {
        public string UserName { get; set; } = "";
    }

    public class UserUpdateDto
    {
        public string UserId { get; set; } = "";
        public string? UserName { get; set; }
        public bool? EnableFlag { get; set; }
    }

    public class HealthMetricCreateDto
    {
        /// <summary>員工編號。前端一律送這個，DDM 內部再換算成 USERS.USER_ID。</summary>
        public string EmployeeId { get; set; } = "";
        /// <summary>直接指定數字 USER_ID；未給（0）時改用 EmployeeId 查。</summary>
        public int UserId { get; set; }
        public decimal? Height { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BloodGlucose { get; set; }
        public string? BloodPressure { get; set; }
        public decimal? ActivityFactor { get; set; }
        public decimal? StressFactor { get; set; }
    }

    public class HealthMetricQueryDto
    {
        public int UserId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class HealthMetricResponseDto
    {
        [JsonPropertyName("MetricId")]
        public int? MetricId { get; set; }
        [JsonPropertyName("UserId")]
        public int? UserId { get; set; }
        [JsonPropertyName("Height")]
        public decimal? Height { get; set; }
        [JsonPropertyName("ActivityFactor")]
        public decimal? ActivityFactor { get; set; }
        [JsonPropertyName("StressFactor")]
        public decimal? StressFactor { get; set; }
        [JsonPropertyName("Weight")]
        public decimal? Weight { get; set; }
        [JsonPropertyName("BloodGlucose")]
        public decimal? BloodGlucose { get; set; }
        [JsonPropertyName("BloodPressure")]
        public string? BloodPressure { get; set; }
        [JsonPropertyName("RecordDate")]
        public DateTime? RecordDate { get; set; }
    }

    // 對應 API_HSN GetDiseaseCategoriesAsync 回傳：CAT_ID AS CategoryId, CAT_NAME AS CatName
    public class DiseaseCategoryResponseDto
    {
        [JsonPropertyName("CategoryId")]
        public int? CategoryId { get; set; }
        [JsonPropertyName("CatName")]
        public string? CatName { get; set; }
    }

    // 對應 API_HSN 的 SaveDiseaseAsync / GetUserDiseasesAsync，上游已統一 PascalCase 別名。
    // CatName 由 GetUserDiseasesAsync 的 JOIN 帶出（新增時為 null）。
    public class UserDiseaseResponseDto
    {
        public int? UserDiseaseId { get; set; }
        public int? UserId { get; set; }
        public int? CategoryId { get; set; }
        public string? CatName { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public class UserDiseaseCreateDto
    {
        public string EmployeeId { get; set; } = "";
        public int CategoryId { get; set; }
    }

    // ===== 飲食禁忌與過敏原（結構比照慢性病）=====

    public class DietRestrictionCategoryDto
    {
        public int? RestrictionId { get; set; }
        public string? RestrictionName { get; set; }
        /// <summary>「過敏原」或「飲食禁忌」</summary>
        public string? RestrictionType { get; set; }
    }

    public class UserDietRestrictionDto
    {
        public int? UserRestrictionId { get; set; }
        public int? UserId { get; set; }
        public int? RestrictionId { get; set; }
        public string? RestrictionName { get; set; }
        public string? RestrictionType { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public class UserDietRestrictionCreateDto
    {
        public string EmployeeId { get; set; } = "";
        public int RestrictionId { get; set; }
    }

    public class NutritionUpdateDto
    {
        public int RecipeId { get; set; }
        public decimal Protein { get; set; }
        public decimal Calories { get; set; }
        public decimal Carbs { get; set; }
        public decimal Fat { get; set; }
    }

    public class RecipeDishCreateDto
    {
        public int RecipeId { get; set; }
        public string DishName { get; set; } = "";
        public string? Amount { get; set; }
    }

    public class RecipeQueryDto
    {
        public string? Keyword { get; set; }
    }

    // 對應 API_HSN GetRecipeListAsync/GetRecipeByIdAsync 回傳：RECIPE_ID, TITLE, INGREDIENTS, CALORIES, PROTEIN
    public class RecipeResponseDto
    {
        [JsonPropertyName("RecipeId")]
        public int? RecipeId { get; set; }
        [JsonPropertyName("Title")]
        public string? Title { get; set; }
        [JsonPropertyName("Ingredients")]
        public string? Ingredients { get; set; }
        [JsonPropertyName("Calories")]
        public decimal? Calories { get; set; }
        [JsonPropertyName("Protein")]
        public decimal? Protein { get; set; }
    }

    public class PhotoResponseDto
    {
        [JsonPropertyName("UniqueId")]
        public string? UniqueId { get; set; }
        [JsonPropertyName("LogId")]
        public string? LogId { get; set; }
        [JsonPropertyName("PhotoId")]
        public string? PhotoId { get; set; }
        [JsonPropertyName("TimingTag")]
        public DateTime? TimingTag { get; set; }
    }

    // 對應 API_HSN SaveCompleteMealPhotoAsync 回傳：{ LogId(int), PhotoId(int) }
    public class SaveMealPhotoResponseDto
    {
        public bool? MealAnalysisQueued { get; set; }
        [JsonPropertyName("LogId")]
        public int? LogId { get; set; }
        [JsonPropertyName("PhotoId")]
        public int? PhotoId { get; set; }
        public DateTime? RecordDate { get; set; }
        public bool AlreadySaved { get; set; }
    }

    // ===== 新增 API DTOs =====

    // 對應 GetDietLogHistoryAsync 回傳欄位
    public class DietLogHistoryDto
    {
        public string? Date { get; set; }
        public int MealCount { get; set; }
        public int PhotoCount { get; set; }
        public decimal? TotalCalories { get; set; }
        public decimal? TotalProtein { get; set; }
        public decimal? TotalCarbs { get; set; }
        public decimal? TotalFat { get; set; }
        public decimal? TotalSodium { get; set; }
        public decimal? TotalFiber { get; set; }
        public int CaloriesKnownCount { get; set; }
        public int ProteinKnownCount { get; set; }
        public int CarbsKnownCount { get; set; }
        public int FatKnownCount { get; set; }
        public int SodiumKnownCount { get; set; }
        public int FiberKnownCount { get; set; }
        public bool NutritionComplete { get; set; }
    }

    // 對應 GetDailyFeedbackAsync 回傳（PascalCase alias）
    public class DailyFeedbackDto
    {
        [JsonPropertyName("DailyAdvice")] public string? DailyAdvice { get; set; }
        [JsonPropertyName("MealAdvices")] public Dictionary<string, string>? MealAdvices { get; set; }
    }

    public class EnsureUserRequestDto
    {
        public string EmployeeId { get; set; } = "";
    }

    public sealed class MealNutritionCorrectionDto
    {
        public decimal? Calories { get; set; }
        public decimal? Protein { get; set; }
        public decimal? Carbs { get; set; }
        public decimal? Fat { get; set; }
        public decimal? Sodium { get; set; }
        public decimal? Fiber { get; set; }
    }

    public class UpdateDietLogRequestDto
    {
        public MealNutritionCorrectionDto? Nutrition { get; set; }
        public int LogId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public string? Ingredients { get; set; }
        public string? Portion { get; set; }
        public string? Notes { get; set; }
    }

    public class ApplyLeftoverRequestDto
    {
        public int LogId { get; set; }
        public decimal? Calories { get; set; }
        public decimal? Protein { get; set; }
        public decimal? Carbs { get; set; }
        public decimal? Fat { get; set; }
        public decimal? Sodium { get; set; }
        public decimal? Fiber { get; set; }
        public decimal? LeftoverWeight { get; set; }
        public string? BreakdownJson { get; set; }
        public string? ExpectedBreakdownVersion { get; set; }
    }

    public sealed class LeftoverSaveResponseDto
    {
        public int LogId { get; set; }
        public int? OwnerUserId { get; set; }
        public DateTime? RecordDate { get; set; }
        public int LeftoverPhotoId { get; set; }
        public int AffectedRows { get; set; }
        public bool Changed { get; set; }
        public bool MealAnalysisQueued { get; set; }
    }

    // ===== 0629 新增 =====

    public class UpdateUserProfileRequestDto
    {
        public string? Medications { get; set; }
        public string EmployeeId { get; set; } = "";
        public string? Gender { get; set; }
        public DateTime? Birthday { get; set; }
        public string? ExperienceMode { get; set; }
    }

    public class HealthMetricRangeDto
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class DailyAnalysisResponseDto
    {
        [JsonPropertyName("Date")] public string? Date { get; set; }
        [JsonPropertyName("ShortJson")] public string? ShortJson { get; set; }
        [JsonPropertyName("FullReport")] public string? FullReport { get; set; }
        [JsonPropertyName("UpdateDt")] public DateTime? UpdateDt { get; set; }
    }

    public class HealthLeafletDto
    {
        [JsonPropertyName("LeafletId")] public int? LeafletId { get; set; }
        [JsonPropertyName("GroupName")] public string? GroupName { get; set; }
        [JsonPropertyName("Title")] public string? Title { get; set; }
        [JsonPropertyName("Content")] public string? Content { get; set; }
        [JsonPropertyName("FileUrl")] public string? FileUrl { get; set; }
        [JsonPropertyName("CreatedAt")] public DateTime? CreatedAt { get; set; }
    }
}
