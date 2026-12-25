using API_HSN.Dtos;
using API_HSN.Models;
using ResponseModel;

namespace API_HSN.Interfaces
{
    public interface IHSNServices
    {
        // ===== USER =====
        Task<ResponseModel<object>> SaveUserNameAsync(UserNameDto d);
        Task<ResponseModel<object>> SaveDiseaseAsync(DiseaseDto d);
        Task<ResponseModel<object>> DeleteDiseaseAsync(DeleteDiseaseDto d);
        Task<ResponseModel<object>> SaveHealthMetricsAsync(HealthMetricsDto d);

        // ===== 飲食禁忌與過敏原 =====
        Task<ResponseModel<object>> GetDietRestrictionCategoriesAsync();
        Task<ResponseModel<object>> GetUserDietRestrictionsAsync(UserIdDto d);
        Task<ResponseModel<object>> SaveDietRestrictionAsync(DietRestrictionDto d);
        Task<ResponseModel<object>> DeleteDietRestrictionAsync(DeleteDietRestrictionDto d);
        Task<ResponseModel<object>> GetUserProfileAsync(UserIdDto d);
        Task<ResponseModel<object>> GetUserListAsync();
        Task<ResponseModel<object>> GetUserByIdAsync(UserIdDto d);
        Task<ResponseModel<object>> UpdateUserAsync(UserUpdateDto d);
        Task<ResponseModel<object>> GetLatestHealthMetricAsync(UserIdDto d);
        Task<ResponseModel<object>> GetHealthMetricHistoryAsync(HealthHistoryQueryDto d);
        Task<ResponseModel<object>> GetDashboardSummaryAsync(DashboardSummaryQueryDto d);
        Task<ResponseModel<object>> GetDiseaseCategoriesAsync();
        Task<ResponseModel<object>> GetUserDiseasesAsync(UserIdDto d);
        Task<ResponseModel<object>> GetRecipeListAsync(RecipeQueryDto d);
        Task<ResponseModel<object>> GetRecipeByIdAsync(RecipeIdDto d);

        // ===== MEAL =====
        Task<ResponseModel<object>> SaveCompleteMealPhotoAsync(CompleteMealPhotoDto d);
        Task<ResponseModel<object>> GetDietLogsAsync(DietLogQueryDto d);
        Task<ResponseModel<object>> GetMealNutritionInputAsync(int logId);
        Task<ResponseModel<object>> FillMealNutritionEstimateAsync(FillMealNutritionEstimateDto request);

        Task<ResponseModel<object>> SavePhotoAsync(MealPhotoDto d);
        Task<ResponseModel<object>> SaveMealTypeAsync(MealTypeDto d);
        Task<ResponseModel<object>> SaveMealTimeAsync(MealTimeDto d);
        Task<ResponseModel<object>> GetPhotosByLogAsync(PhotoLogQueryDto d);
        Task<ResponseModel<object>> GetPhotoByIdAsync(PhotoIdQueryDto d);

        // ===== AI =====
        Task<ResponseModel<object>> SaveRecipeAsync(RecipeDto d);
        Task<ResponseModel<object>> SaveIngredientsAsync(IngredientsDto d);
        Task<ResponseModel<object>> SaveNutritionAsync(NutritionDto d);
        Task<ResponseModel<object>> SaveDishAsync(RecipeDishDto d);
        Task<ResponseModel<object>> SaveRecommendAsync(RecommendDto d);
        Task<ResponseModel<object>> SaveAdviceAsync(AdviceDto d);
        Task<ResponseModel<object>> SaveVlmAnalysisResultAsync(VlmAnalysisResultDto d);

        // ===== 新增 API =====
        Task<PaginatedResponse> GetDietLogHistoryAsync(DietLogHistoryQueryDto d);
        Task<ResponseModel<object>> GetDailyFeedbackAsync(DailyFeedbackQueryDto d);
        Task<ResponseModel<object>> EnsureUserExistsAsync(EnsureUserDto d);
        Task<ResponseModel<object>> DeleteDietLogAsync(DeleteDietLogDto d);
        Task<ResponseModel<object>> UpdateDietLogAsync(UpdateDietLogDto d);
        Task<ResponseModel<object>> ApplyLeftoverAsync(ApplyLeftoverDto d);
        Task<ResponseModel<object>> DeleteLeftoverAsync(DeleteLeftoverDto d);

        // ===== 0629 新增 =====
        Task<ResponseModel<object>> GetDailyAnalysisAsync(DailyAnalysisQueryDto d);
        Task<ResponseModel<object>> UpdateUserProfileAsync(UpdateUserProfileDto d);
        Task<ResponseModel<object>> GetHealthLeafletsAsync();
        Task<ResponseModel<object>> GetHealthLeafletByIdAsync(int leafletId);
    }
}
