namespace WEB_HSN.Dtos.Hsn
{
    public class GpuRecognizeResultDto
    {
        public int Status { get; set; }
        public string? Description { get; set; }
        public string? UserMessage { get; set; }
        public bool UnreadableImage { get; set; }
        public GpuFoodDataDto? Data { get; set; }
    }

    public class GpuFoodDataDto
    {
        public HSN.FoodSafety.FoodConflict[]? FoodConflicts { get; set; }
        public string? FoodName { get; set; }
        public string? Region { get; set; }
        public decimal? Confidence { get; set; }
        public List<string> Warnings { get; set; } = [];
        public bool NeedsManualReview { get; set; } = true;
        public GpuFoodAnalysisDto? Analysis { get; set; }

        /// <summary>AgentBuilder (HSN_MEAL) 第二段分析報告，結合疾病/檢驗的個人化飲食建議</summary>
        public string? AgentReport { get; set; }
    }

    public class GpuFoodAnalysisDto
    {
        public string? FoodName { get; set; }
        public List<string>? Ingredients { get; set; }
        public string? CookingMethod { get; set; }
        public string? EstimatedPortion { get; set; }
        public decimal? FoodWeight { get; set; }
        public string? NutritionReference { get; set; }
        public GpuNutritionDto? Nutrition { get; set; }
    }

    public sealed record MealSaveReceipt(int LogId, bool? MealAnalysisQueued, DateTime? RecordDate, bool AlreadySaved);

    public class GpuNutritionDto
    {
        public string? Calories { get; set; }
        public string? Protein { get; set; }
        public string? Fat { get; set; }
        public string? Carbs { get; set; }
        public string? Fiber { get; set; }
        public string? Sodium { get; set; }
        public string? Note { get; set; }
    }
}
