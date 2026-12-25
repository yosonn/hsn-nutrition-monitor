using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;

namespace API_HSN.Dtos
{
    // ===== 查詢專用 =====
    public class UserIdDto
    {
        public int UserId { get; set; }
    }

    // ===== USER 相關 =====
    public class UserNameDto
    {
        public string UserName { get; set; }
    }

    public class UserUpdateDto
    {
        public string UserId { get; set; }
        public string? UserName { get; set; }
        public bool? EnableFlag { get; set; }
    }

    public class DiseaseDto
    {
        public int UserId { get; set; }
        public int CategoryId { get; set; }
    }

    public class DeleteDiseaseDto
    {
        public int UserDiseaseId { get; set; }
    }

    // ===== 飲食禁忌與過敏原 =====
    public class DietRestrictionDto
    {
        public int UserId { get; set; }
        public int RestrictionId { get; set; }
    }

    public class DeleteDietRestrictionDto
    {
        public int UserRestrictionId { get; set; }
    }

    public class HealthMetricsDto
    {
        public int UserId { get; set; }
        public decimal? Height { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BloodGlucose { get; set; }
        public string? BloodPressure { get; set; }
        public decimal? ActivityFactor { get; set; }
        public decimal? StressFactor { get; set; }
    }

    public class UserResponseDto
    {
        public int? UserId { get; set; }
        public string? UserName { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public class HealthMetricResponseDto
    {
        public int? MetricId { get; set; }
        public int? UserId { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BloodGlucose { get; set; }
        public string? BloodPressure { get; set; }
        public DateTime? RecordDate { get; set; }
    }

    public class UserProfileDto
    {
        public string UserName { get; set; }
        public List<string> Diseases { get; set; } = new List<string>();
        public decimal? Height { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BloodGlucose { get; set; }
        public string BloodPressure { get; set; }
        public decimal? BMI { get; set; }
    }

    // ===== MEAL 相關 =====

    // 🚀 全新整合版：一次上傳照片、紀錄與 AI 分析
    public class CompleteMealPhotoDto
    {
        public string UserId { get; set; }
        public string? MealType { get; set; }
        public DateTime? RecordDate { get; set; }
        public IFormFile Photo { get; set; }
        public Guid? SubmissionId { get; set; }
        public string? GpuResultJson { get; set; } // 模擬接收 GPU 或 DDM 的分析結果
        public decimal? Calories { get; set; }
        public decimal? Protein { get; set; }
        public decimal? Carbs { get; set; }
        public decimal? Fat { get; set; }
        public decimal? Sodium { get; set; }
        public decimal? Fiber { get; set; }
        public decimal? Confidence { get; set; }
        public string? WarningsJson { get; set; }
        public bool? NeedsManualReview { get; set; }
        public int EstimatedNutrients { get; set; }
        // 使用者在辨識結果上確認／修改後的內容，寫進 DIET_LOGS
        public string? MealName { get; set; }
        public string? Ingredients { get; set; }
        public string? Portion { get; set; }
        public string? Notes { get; set; }
        public decimal? FoodWeight { get; set; }
    }

    public class DietLogDetailDto
    {
        public DateTime? RecordDate { get; set; }
        public string MealName { get; set; }
        public decimal TotalCalories { get; set; }
        public string DietaryAdvice { get; set; }
        public string RecipeContent { get; set; }
        public string PhotoBase64 { get; set; }
    }

    public sealed class FillMealNutritionEstimateDto
    {
        public int LogId { get; init; }
        public int AnalysisId { get; init; }
        public string? MealName { get; init; }
        public string? Ingredients { get; init; }
        public decimal? OriginalWeight { get; init; }
        public decimal? EstimatedWeight { get; init; }
        public decimal? Calories { get; init; }
        public decimal? Protein { get; init; }
        public decimal? Carbs { get; init; }
        public decimal? Fat { get; init; }
        public decimal? Sodium { get; init; }
        public decimal? Fiber { get; init; }
        public string? NutritionNote { get; init; }
    }

    // (保留原本單一上傳的 DTO 以防舊功能需要)
    public class MealPhotoDto
    {
        public string LogId { get; set; }
        public IFormFile Photo { get; set; }
    }
    public class MealTypeDto
    {
        public string UserId { get; set; }
        public string LogId { get; set; }
        public string MealType { get; set; }
    }
    public class MealTimeDto
    {
        public string UserId { get; set; }
        public string LogId { get; set; }
        public DateTime RecordTime { get; set; }
    }

    public class PhotoLogQueryDto
    {
        public int LogId { get; set; }
    }

    public class PhotoIdQueryDto
    {
        public int PhotoId { get; set; }
    }

    // ===== AI 相關 =====
    public class RecipeDto
    {
        public string RecipeId { get; set; }
        public string Title { get; set; }
    }

    public class IngredientsDto
    {
        public string RecipeId { get; set; }
        public string Ingredients { get; set; }
    }

    public class NutritionDto
    {
        public int RecipeId { get; set; }
        public decimal Protein { get; set; }
        public decimal Calories { get; set; }
        public decimal Carbs { get; set; }
        public decimal Fat { get; set; }
    }

    public class RecipeDishDto
    {
        public int RecipeId { get; set; }
        public string DishName { get; set; } = "";
        public string? Amount { get; set; }
    }

    public class RecommendDto
    {
        public string RecipeId { get; set; }
        public string DiseaseId { get; set; }
        public int IsRecommended { get; set; }
    }

    public class AdviceDto
    {
        public string PhotoId { get; set; }
        public string Remark { get; set; }
    }

    public class VlmAnalysisResultDto
    {
        public string Remark { get; set; }
        public int IsRecommended { get; set; }

        // 為了應付資料庫的 NOT NULL 必填檢查，允許前端不傳，由後端防呆處理
        public string? RecipeId { get; set; }
        public string? DiseaseId { get; set; }
    }

    // ===== 新增 API =====
    public class DietLogHistoryQueryDto
    {
        public int UserId { get; set; }
        public int DaysBack { get; set; } = 7;
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }

    public class DailyFeedbackQueryDto
    {
        public int UserId { get; set; }
        public DateTime TargetDate { get; set; }
    }

    public class HealthHistoryQueryDto
    {
        public int UserId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class DashboardSummaryQueryDto
    {
        public int UserId { get; set; }
        public DateTime TargetDate { get; set; }
    }

    public class DietLogQueryDto : DashboardSummaryQueryDto
    {
        public int? LogId { get; set; }
        public bool IncludePhotos { get; set; } = true;
    }

    public class RecipeQueryDto
    {
        public string? Keyword { get; set; }
    }

    public class RecipeIdDto
    {
        public string RecipeId { get; set; } = "";
    }

    public class EnsureUserDto
    {
        public string EmployeeId { get; set; } = "";
    }

    public class DeleteDietLogDto
    {
        public int LogId { get; set; }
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

    public class UpdateDietLogDto
    {
        public MealNutritionCorrectionDto? Nutrition { get; set; }
        public int LogId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public string? Ingredients { get; set; }
        public string? Portion { get; set; }
        public string? Notes { get; set; }
    }

    public class ApplyLeftoverDto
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
        public IFormFile? Photo { get; set; }
    }

    public class DeleteLeftoverDto
    {
        public int LogId { get; set; }
    }

    public class DailyAnalysisQueryDto
    {
        public int UserId { get; set; }
        public DateTime TargetDate { get; set; }
    }

    public class UpdateUserProfileDto
    {
        public string? Medications { get; set; }
        public string EmployeeId { get; set; } = "";
        public string? Gender { get; set; }
        public DateTime? Birthday { get; set; }
        public string? ExperienceMode { get; set; }
    }
}
