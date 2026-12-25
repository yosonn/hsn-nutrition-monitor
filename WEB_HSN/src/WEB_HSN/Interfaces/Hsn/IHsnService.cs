using ResponseModel;
using HSN.Leftovers;
using WEB_HSN.Dtos.Hsn;
using WEB_HSN.Interfaces.Common;

namespace WEB_HSN.Interfaces.Hsn;

public interface IHsnService : IApiService
{
    Task<(LoginResultDto? result, string? error)> LoginAsync(string employeeId, string password);
    Task<(bool success, string? error)> RegisterAsync(string employeeId, string password, string? displayName);
    Task<UserProfileDto?> GetUserProfileAsync(string employeeId);
    Task<DashboardSummaryDto?> GetDashboardSummaryAsync(string employeeId, DateTime targetDate);
    Task<List<DietLogDetailDto>?> GetDietLogsAsync(string employeeId, DateTime targetDate,
        int? logId = null, bool includePhotos = true);
    Task<bool> EstimateSavedMealAsync(int logId);
    Task<List<DietLogHistoryDto>?> GetDietLogHistoryAsync(string employeeId, int daysBack = 30);
    Task<DailyFeedbackDto?> GetDailyFeedbackAsync(string employeeId, DateTime targetDate);
    Task<DailyAnalysisDto?> GetDailyAnalysisAsync(string employeeId, DateTime targetDate);
    Task<GpuRecognizeResultDto?> RecognizeFoodAsync(byte[] imageBytes, string fileName, string employeeId,
        string? mealType = null, DateTime? recordDate = null, bool includeNutrition = true,
        CancellationToken cancellationToken = default);
    Task EnsureUserExistsAsync(string employeeId, string? userName);
    Task<(string? Error, MealSaveReceipt? Receipt)> SaveMealAsync(byte[] imageBytes, string fileName, string employeeId, string? mealType, DateTime? recordDate, string? gpuResultJson,
        decimal? foodWeight = null, string? mealName = null, string? ingredients = null, string? portion = null, string? notes = null, GpuNutritionDto? confirmedNutrition = null, Guid? submissionId = null);
    Task<bool> DeleteDietLogAsync(string logId);
    Task<bool> UpdateDietLogAsync(string logId, string? mealType, string? mealName, string? ingredients, string? portion = null, string? notes = null, MealNutritionCorrectionDto? nutrition = null);
    Task<LeftoverPreviewDto?> PreviewLeftoverAsync(byte[] imageBytes, string fileName, int logId,
        DateOnly recordDate, CancellationToken cancellationToken);
    Task<bool> ApplyLeftoverAsync(
        byte[] imageBytes, string fileName,
        string logId, string previewTicket,
        decimal? leftoverCalories, decimal? leftoverProtein, decimal? leftoverCarbs, decimal? leftoverFat,
        decimal? leftoverSodium, decimal? leftoverFiber,
        decimal? foodWeight = null,
        LeftoverBreakdown? breakdown = null);
    Task<bool> ApplyManualLeftoverAsync(
        string logId, decimal? leftoverWeight,
        decimal? calories, decimal? protein, decimal? carbs, decimal? fat,
        decimal? sodium, decimal? fiber,
        LeftoverBreakdown? breakdown = null, string? expectedBreakdownVersion = null);
    Task<bool> DeleteLeftoverAsync(string logId);
    Task<HSN.FoodSafety.FoodSafetyProfile?> GetFoodSafetyProfileAsync();
    Task<(int Status, HSN.FoodSafety.FoodSafetyProfile? Profile)> SaveFoodSafetyProfileAsync(HSN.FoodSafety.FoodSafetyUpdate update);
    Task<HSN.FoodSafety.FoodConflict[]?> CheckFoodSafetyAsync(HSN.FoodSafety.FoodSafetyCheck check);
    Task<HSN.FoodSafety.FoodConflict[]?> GetFoodConflictsAsync(HSN.FoodSafety.FoodSafetyDay day);
    Task<List<DiseaseCategoryDto>?> GetDiseaseCategoriesAsync();
    Task<List<UserDiseaseDto>?> GetUserDiseasesAsync(string employeeId);
    Task<(bool Success, string? Error)> AddUserDiseaseAsync(string employeeId, int categoryId);
    Task<bool> RemoveUserDiseaseAsync(string userDiseaseId);
    Task<List<DietRestrictionCategoryDto>?> GetDietRestrictionCategoriesAsync();
    Task<List<UserDietRestrictionDto>?> GetUserDietRestrictionsAsync(string employeeId);
    Task<(bool Success, string? Error)> AddUserDietRestrictionAsync(string employeeId, int restrictionId);
    Task<bool> RemoveUserDietRestrictionAsync(string userRestrictionId);
    Task<bool> RecordHealthMetricAsync(string employeeId, int? height, decimal? weight,
        decimal? bloodGlucose = null, string? bloodPressure = null,
        decimal? activityFactor = null, decimal? stressFactor = null);
    Task<bool> UpdateUserProfileAsync(string employeeId, string? gender, DateTime? birthday, string? experienceMode = null, string? medications = null);
    Task<List<HealthLeafletGroupDto>?> GetHealthLeafletsAsync();
    Task<HealthLeafletContentDto?> DownloadHealthLeafletAsync(string leafletId);
    Task<List<AiJobDto>> GetAiJobsAsync(string? status = null, int limit = 50,
        string? jobType = null, string? entityId = null, bool includeHistory = false);
    Task<AiJobDto?> GetAiJobAsync(Guid jobId);
    Task<AiJobDto?> QueueDailyAnalysisAsync(DateTime targetDate);
    Task<AiJobDto?> QueueMealAnalysisAsync(string logId, DateTime recordDate);
    Task<AiJobDto?> RetryAiJobAsync(Guid jobId);
    Task<bool> CancelAiJobAsync(Guid jobId);
    Task<List<NutritionProductDto>> GetNutritionProductsAsync(bool includeInactive = false);
    Task<NutritionProductDto?> SaveNutritionProductAsync(NutritionProductSaveDto request);
    Task<bool> DeactivateNutritionProductAsync(Guid productId);
    Task<bool> SaveNutritionProductImageAsync(Guid productId, byte[] bytes, string fileName, string contentType);
    Task<AiJobDto?> QueueNutritionLabelAsync(Guid productId, byte[] bytes, string fileName, string contentType);
    Task<NutritionLabelDraftDto?> GetNutritionLabelDraftAsync(Guid jobId);
    Task<bool> ConfirmNutritionLabelDraftAsync(NutritionLabelDraftConfirmRequestDto request);
    Task<NutritionProductUseResultDto?> RecordNutritionProductUseAsync(
        Guid productId, decimal quantity, string unitMode, string mealType, DateTime usedAt, string? notes);
    Task<NutritionTargetDto?> GetNutritionTargetsAsync();
    Task<NutritionTargetDto?> SaveNutritionTargetsAsync(NutritionTargetDto request);
    Task<List<NutritionAlertDto>?> RefreshNutritionAlertsAsync(DateTime targetDate, bool dayComplete);
    Task<List<NutritionAlertDto>?> GetNutritionAlertsAsync(DateTime? targetDate = null, bool activeOnly = true);
    Task<bool> ReadNutritionAlertAsync(Guid alertId);
    Task<List<HealthRecordDto>> GetMyHealthHistoryAsync(DateTime? startDate = null, DateTime? endDate = null);
    Task<AiJobDto?> QueueHealthyRecipeAsync(string mealType, string sourcePreference, IReadOnlyList<string>? carePlanFoods = null);
    Task<UsageReportDto?> GetUsageReportAsync();
}
