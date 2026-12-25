using API_HSN.Dtos;
using API_HSN.Extensions;
using API_HSN.Helpers;
using API_HSN.Interfaces;
using API_HSN.Security;
using Microsoft.AspNetCore.Mvc;

namespace API_HSN.EndPoints
{
    public class HSNEndPoints : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var g = app.MapGroup("hsn")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            // ===== USER =====
            g.MapPost("/user/name", (IHSNServices s, [FromBody] UserNameDto d) => ApiWrapper.Handle(() => s.SaveUserNameAsync(d)))
                .RequireAuthorization("AdminOnly");
            g.MapPost("/user/disease", (IHSNServices s, [FromBody] DiseaseDto d) => ApiWrapper.Handle(() => s.SaveDiseaseAsync(d)));
            g.MapPost("/disease/user-remove", (IHSNServices s, [FromBody] DeleteDiseaseDto d) => ApiWrapper.Handle(() => s.DeleteDiseaseAsync(d)));

            // ===== 飲食禁忌與過敏原 =====
            g.MapPost("/restriction/categories", (IHSNServices s) => ApiWrapper.Handle(() => s.GetDietRestrictionCategoriesAsync()));
            g.MapPost("/restriction/user-list", (IHSNServices s, [FromBody] UserIdDto d) => ApiWrapper.Handle(() => s.GetUserDietRestrictionsAsync(d)));
            g.MapPost("/user/restriction", (IHSNServices s, [FromBody] DietRestrictionDto d) => ApiWrapper.Handle(() => s.SaveDietRestrictionAsync(d)));
            g.MapPost("/restriction/user-remove", (IHSNServices s, [FromBody] DeleteDietRestrictionDto d) => ApiWrapper.Handle(() => s.DeleteDietRestrictionAsync(d)));

            g.MapPost("/user/health-metrics", async (IHSNServices s, [FromBody] HealthMetricsDto d) =>
            {
                if (d.Weight.HasValue && (d.Weight < 1 || d.Weight > 500))
                    return ApiResult.Fail("weight 需在 1-500 kg 之間");
                return Results.Ok(await s.SaveHealthMetricsAsync(d));
            });

            g.MapPost("/user/profile", (IHSNServices s, [FromBody] UserIdDto d) => ApiWrapper.Handle(() => s.GetUserProfileAsync(d)));
            g.MapPost("/user/list", (IHSNServices s) => ApiWrapper.Handle(() => s.GetUserListAsync()))
                .RequireAuthorization("AdminOnly");
            g.MapPost("/user/get-by-id", (IHSNServices s, [FromBody] UserIdDto d) => ApiWrapper.Handle(() => s.GetUserByIdAsync(d)));
            g.MapPost("/user/update", (IHSNServices s, [FromBody] UserUpdateDto d) => ApiWrapper.Handle(() => s.UpdateUserAsync(d)));

            g.MapPost("/health/latest", (IHSNServices s, [FromBody] UserIdDto d) => ApiWrapper.Handle(() => s.GetLatestHealthMetricAsync(d)));
            g.MapPost("/health/history", (IHSNServices s, [FromBody] HealthHistoryQueryDto d) => ApiWrapper.Handle(() => s.GetHealthMetricHistoryAsync(d)));
            g.MapPost("/dashboard/summary", (IHSNServices s, [FromBody] DashboardSummaryQueryDto d) => ApiWrapper.Handle(() => s.GetDashboardSummaryAsync(d)));
            g.MapPost("/disease/categories", (IHSNServices s) => ApiWrapper.Handle(() => s.GetDiseaseCategoriesAsync()));
            g.MapPost("/disease/user-list", (IHSNServices s, [FromBody] UserIdDto d) => ApiWrapper.Handle(() => s.GetUserDiseasesAsync(d)));
            g.MapPost("/recipe/list", (IHSNServices s, [FromBody] RecipeQueryDto d) => ApiWrapper.Handle(() => s.GetRecipeListAsync(d)));
            g.MapPost("/recipe/detail", (IHSNServices s, [FromBody] RecipeIdDto d) => ApiWrapper.Handle(() => s.GetRecipeByIdAsync(d)));

            // ===== MEAL =====
            g.MapPost("/meal/upload-complete", (IHSNServices s, [FromForm] CompleteMealPhotoDto d) =>
                ApiWrapper.Handle(() => s.SaveCompleteMealPhotoAsync(d)))
                .DisableAntiforgery();

            g.MapPost("/meal/logs", (IHSNServices s, [FromBody] DietLogQueryDto d) => ApiWrapper.Handle(() => s.GetDietLogsAsync(d)));
            g.MapPost("/meal/estimate-input", (IHSNServices s, [FromBody] PhotoLogQueryDto d) =>
                ApiWrapper.Handle(() => s.GetMealNutritionInputAsync(d.LogId)));
            g.MapPost("/meal/estimate-fill", (IHSNServices s, [FromBody] FillMealNutritionEstimateDto d) =>
                ApiWrapper.Handle(() => s.FillMealNutritionEstimateAsync(d)));

            g.MapPost("/meal/photo", (IHSNServices s, [FromForm] MealPhotoDto d) => ApiWrapper.Handle(() => s.SavePhotoAsync(d))).DisableAntiforgery();
            g.MapPost("/meal/type", (IHSNServices s, [FromBody] MealTypeDto d) => ApiWrapper.Handle(() => s.SaveMealTypeAsync(d)));
            g.MapPost("/meal/time", (IHSNServices s, [FromBody] MealTimeDto d) => ApiWrapper.Handle(() => s.SaveMealTimeAsync(d)));
            g.MapPost("/photo/by-log", (IHSNServices s, [FromBody] PhotoLogQueryDto d) => ApiWrapper.Handle(() => s.GetPhotosByLogAsync(d)));
            g.MapPost("/photo/by-id", (IHSNServices s, [FromBody] PhotoIdQueryDto d) => ApiWrapper.Handle(() => s.GetPhotoByIdAsync(d)));

            // ===== AI =====
            g.MapPost("/ai/recipe", (IHSNServices s, [FromBody] RecipeDto d) => ApiWrapper.Handle(() => s.SaveRecipeAsync(d))).RequireAuthorization("AdminOnly");
            g.MapPost("/ai/ingredients", (IHSNServices s, [FromBody] IngredientsDto d) => ApiWrapper.Handle(() => s.SaveIngredientsAsync(d))).RequireAuthorization("AdminOnly");
            g.MapPost("/ai/nutrition", (IHSNServices s, [FromBody] NutritionDto d) => ApiWrapper.Handle(() => s.SaveNutritionAsync(d))).RequireAuthorization("AdminOnly");
            g.MapPost("/ai/dish", (IHSNServices s, [FromBody] RecipeDishDto d) => ApiWrapper.Handle(() => s.SaveDishAsync(d))).RequireAuthorization("AdminOnly");
            g.MapPost("/ai/recommend", (IHSNServices s, [FromBody] RecommendDto d) => ApiWrapper.Handle(() => s.SaveRecommendAsync(d))).RequireAuthorization("AdminOnly");
            g.MapPost("/ai/advice", (IHSNServices s, [FromBody] AdviceDto d) => ApiWrapper.Handle(() => s.SaveAdviceAsync(d)));
            g.MapPost("/ai/vlm-analysis-result", (IHSNServices s, [FromBody] VlmAnalysisResultDto d) => ApiWrapper.Handle(() => s.SaveVlmAnalysisResultAsync(d))).RequireAuthorization("AdminOnly");

            // ===== 新增 API =====
            g.MapPost("/meal/history", async (IHSNServices s, [FromBody] DietLogHistoryQueryDto d) =>
                Results.Ok(await s.GetDietLogHistoryAsync(d)));

            g.MapPost("/meal/daily-feedback", (IHSNServices s, [FromBody] DailyFeedbackQueryDto d) => ApiWrapper.Handle(() => s.GetDailyFeedbackAsync(d)));

            g.MapPost("/user/ensure-exists", async (IHSNServices s, [FromBody] EnsureUserDto d) =>
            {
                if (string.IsNullOrWhiteSpace(d.EmployeeId))
                    return ApiResult.Fail("employeeId 不得為空");
                return Results.Ok(await s.EnsureUserExistsAsync(d));
            });

            g.MapDelete("/meal/log", (IHSNServices s, [FromQuery] int logId) => ApiWrapper.Handle(() => s.DeleteDietLogAsync(new DeleteDietLogDto { LogId = logId })));
            g.MapPut("/meal/log", (IHSNServices s, [FromBody] UpdateDietLogDto d) => ApiWrapper.Handle(() => s.UpdateDietLogAsync(d)));

            g.MapPost("/meal/apply-leftover", async (IHSNServices s, [FromForm] ApplyLeftoverDto d) =>
            {
                if (d.LogId <= 0)
                    return ApiResult.Fail("logId 不得為空或無效");
                if (d.Calories.HasValue && d.Calories < 0)
                    return ApiResult.Fail("leftoverCalories 不可為負數");
                return Results.Ok(await s.ApplyLeftoverAsync(d));
            }).DisableAntiforgery();

            g.MapDelete("/meal/leftover", (IHSNServices s, [FromQuery] int logId) => ApiWrapper.Handle(() => s.DeleteLeftoverAsync(new DeleteLeftoverDto { LogId = logId })));

            // ===== 0629 新增 =====
            g.MapPost("/user/daily-analysis", (IHSNServices s, [FromBody] DailyAnalysisQueryDto d) => ApiWrapper.Handle(() => s.GetDailyAnalysisAsync(d)));
            g.MapPost("/user/update-profile", (IHSNServices s, [FromBody] UpdateUserProfileDto d) => ApiWrapper.Handle(() => s.UpdateUserProfileAsync(d)));
            g.MapGet("/health/leaflets", (IHSNServices s) => ApiWrapper.Handle(() => s.GetHealthLeafletsAsync()));
            g.MapGet("/health/leaflet", (IHSNServices s, [FromQuery] int leafletId) => ApiWrapper.Handle(() => s.GetHealthLeafletByIdAsync(leafletId)));
        }
    }
}
