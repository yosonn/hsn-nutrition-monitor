using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Models;
using API_HSN_DDM.Services;

namespace API_HSN_DDM.Interfaces
{
    public interface IHsnHttpServices
    {
        // ===== HSN 核心 =====
        Task<ResponseModel<UserProfileDto>?> GetUserProfileAsync(string userId);
        Task<ResponseModel<DietLogDetailDto>?> GetDietLogsAsync(string userId, DateTime targetDate,
            int? logId = null, bool includePhotos = true);
        Task<ResponseModel<MealNutritionInputDto>?> GetMealNutritionInputAsync(int logId);
        Task<ResponseModel<object>?> FillMealNutritionEstimateAsync(int logId, MealNutritionInputDto input, MealEstimate estimate);
        Task<ResponseModel<DashboardSummaryDto>?> GetDashboardSummaryAsync(string userId, DateTime targetDate);

        // ===== USER =====
        Task<ResponseModel<UserResponseDto>?> GetUserListAsync();
        Task<ResponseModel<UserResponseDto>?> GetUserByIdAsync(string userId);
        Task<ResponseModel<UserResponseDto>?> CreateUserAsync(UserCreateDto dto);
        Task<ResponseModel<UserResponseDto>?> UpdateUserAsync(UserUpdateDto dto);

        // ===== 飲食禁忌與過敏原 =====
        Task<ResponseModel<DietRestrictionCategoryDto>?> GetDietRestrictionCategoriesAsync();
        Task<ResponseModel<UserDietRestrictionDto>?> GetUserDietRestrictionsAsync(string employeeId);
        Task<ResponseModel<UserDietRestrictionDto>?> AddUserDietRestrictionAsync(UserDietRestrictionCreateDto dto);
        Task<ResponseModel<object>?> RemoveUserDietRestrictionAsync(string userRestrictionId);

        // ===== HEALTH METRICS =====
        Task<ResponseModel<HealthMetricResponseDto>?> RecordHealthMetricAsync(HealthMetricCreateDto dto);
        Task<ResponseModel<HealthMetricResponseDto>?> GetLatestHealthMetricAsync(string userId);
        Task<ResponseModel<HealthMetricResponseDto>?> GetHealthMetricHistoryAsync(HealthMetricQueryDto dto);

        // ===== DISEASE =====
        Task<ResponseModel<DiseaseCategoryResponseDto>?> GetDiseaseCategoriesAsync();
        Task<ResponseModel<UserDiseaseResponseDto>?> GetUserDiseasesAsync(string userId);
        Task<ResponseModel<UserDiseaseResponseDto>?> AddUserDiseaseAsync(UserDiseaseCreateDto dto);
        Task<ResponseModel<object>?> RemoveUserDiseaseAsync(string userDiseaseId);

        // ===== RECIPE =====
        Task<ResponseModel<RecipeResponseDto>?> GetRecipeListAsync(RecipeQueryDto dto);
        Task<ResponseModel<RecipeResponseDto>?> GetRecipeByIdAsync(string recipeId);
        Task<ResponseModel<object>?> UpdateRecipeNutritionAsync(NutritionUpdateDto dto);
        Task<ResponseModel<object>?> AddRecipeDishAsync(RecipeDishCreateDto dto);

        // ===== PHOTO =====
        Task<ResponseModel<PhotoResponseDto>?> GetPhotosByLogAsync(string logId);
        Task<ResponseModel<PhotoResponseDto>?> GetPhotoByIdAsync(string photoId);
        // employeeId 為員工編號，內部會換算成 USERS.USER_ID 再送給 API_HSN
        Task<ResponseModel<SaveMealPhotoResponseDto>?> SaveMealPhotoAsync(
    byte[] imageBytes, string fileName,
    string employeeId, string? mealType, DateTime? recordDate, string gpuResultJson,
    decimal? calories = null, decimal? protein = null, decimal? carbs = null, decimal? fat = null,
    decimal? sodium = null, decimal? fiber = null, decimal? confidence = null,
    string? warningsJson = null, bool? needsManualReview = null,
    string? mealName = null, string? ingredients = null, string? portion = null, string? notes = null,
    decimal? foodWeight = null, int estimatedNutrients = 0, Guid? submissionId = null);

        Task SaveMealPhotoAsync(
            string filePath, string fileName,
            string employeeId, string? mealType, DateTime? recordDate, string gpuResultJson,
            decimal? calories = null, decimal? protein = null, decimal? carbs = null, decimal? fat = null,
            decimal? sodium = null, decimal? fiber = null, decimal? confidence = null,
            string? warningsJson = null, bool? needsManualReview = null,
            string? mealName = null, string? ingredients = null, string? portion = null, string? notes = null,
            decimal? foodWeight = null);

        // ===== AUTH =====
        Task<object?> LoginAsync(string username, string password);
        Task<object?> RegisterAsync(string username, string password, string? displayName = null);
        Task<object?> ChangePasswordAsync(string username, string oldPassword, string newPassword);
        Task<object?> GetAccountListAsync();
        Task<object?> DeleteAccountAsync(string username);

        // ===== 新增 API =====
        Task<object?> GetDietLogHistoryAsync(string employeeId, int daysBack, int pageNumber = 1, int pageSize = 10);
        Task<ResponseModel<DailyFeedbackDto>?> GetDailyFeedbackAsync(string employeeId, DateTime targetDate);
        Task<ResponseModel<UserResponseDto>?> EnsureUserExistsAsync(EnsureUserRequestDto dto);
        Task<ResponseModel<object>?> DeleteDietLogAsync(int logId);
        Task<ResponseModel<object>?> UpdateDietLogAsync(UpdateDietLogRequestDto dto);
        Task<ResponseModel<LeftoverSaveResponseDto>?> ApplyLeftoverAsync(ApplyLeftoverRequestDto dto, byte[]? photoBytes, string? fileName);
        Task<ResponseModel<LeftoverSaveResponseDto>?> DeleteLeftoverAsync(int logId);


        // ===== 0629 新增 =====
        Task<ResponseModel<object>?> GetDailyAnalysisAsync(string employeeId, DateTime targetDate);
        Task<ResponseModel<object>?> UpdateUserProfileAsync(UpdateUserProfileRequestDto dto);
        Task<ResponseModel<object>?> GetHealthLeafletsAsync();
        Task<ResponseModel<object>?> DownloadHealthLeafletAsync(string leafletId);

        Task<AiJobDto?> EnqueueAiJobAsync(AiJobEnqueueRequestDto request);
        Task<IReadOnlyList<AiJobDto>?> GetAiJobsAsync(AiJobListRequestDto request);
        Task<long?> GetAiContextVersionAsync();
        Task<AiJobDto?> GetAiJobAsync(Guid jobId);
        Task<bool> CancelAiJobAsync(Guid jobId);
        Task<AiJobDto?> RetryAiJobAsync(Guid jobId);
        Task<IReadOnlyList<NutritionProductDto>?> GetNutritionProductsAsync(NutritionProductListRequestDto request);
        Task<NutritionProductDto?> GetNutritionProductAsync(Guid productId);
        Task<NutritionProductDto?> SaveNutritionProductAsync(NutritionProductSaveDto request);
        Task<bool> DeactivateNutritionProductAsync(Guid productId);
        Task<NutritionProductImageDto?> GetNutritionProductImageAsync(Guid productId);
        Task<bool> SaveNutritionProductImageAsync(Guid productId, byte[] bytes, string fileName, string contentType);
        Task<NutritionProductUseResultDto?> RecordNutritionProductUseAsync(NutritionProductUseRequestDto request);
        Task<AiJobDto?> QueueNutritionLabelAsync(Guid productId, byte[] bytes, string fileName, string contentType);
        Task<NutritionLabelDraftDto?> GetNutritionLabelDraftAsync(Guid jobId);
        Task<bool> ConfirmNutritionLabelDraftAsync(NutritionLabelDraftConfirmRequestDto request);
        Task<NutritionTargetDto?> GetNutritionTargetsAsync();
        Task<NutritionTargetDto?> SaveNutritionTargetsAsync(NutritionTargetDto request);
        Task<IReadOnlyList<NutritionAlertDto>?> RefreshNutritionAlertsAsync(NutritionAlertRefreshDto request);
        Task<IReadOnlyList<NutritionAlertDto>?> ListNutritionAlertsAsync(NutritionAlertListDto request);
        Task<bool> ReadNutritionAlertAsync(Guid alertId);
        Task<AiJobDto?> EnqueueHealthyRecipeAsync(HealthyRecipeQueueRequestDto request);
        Task<HSN.FoodSafety.FoodSafetyProfile?> GetFoodSafetyProfileAsync();
        Task<(int Status, HSN.FoodSafety.FoodSafetyProfile? Profile)> SaveFoodSafetyProfileAsync(HSN.FoodSafety.FoodSafetyUpdate request);
        Task<HSN.FoodSafety.FoodConflict[]?> CheckFoodSafetyAsync(HSN.FoodSafety.FoodSafetyCheck request);
        Task<HSN.FoodSafety.FoodConflict[]?> GetFoodConflictsAsync(HSN.FoodSafety.FoodSafetyDay request);
        Task<UsageReportDto?> GetUsageReportAsync();
    }
}
