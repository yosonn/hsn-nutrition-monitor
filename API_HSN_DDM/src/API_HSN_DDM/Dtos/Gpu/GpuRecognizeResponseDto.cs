namespace API_HSN_DDM.Dtos.Gpu
{
    /// <summary>
    /// 舊 WEB 相容的辨識結果外殼；provider 內部一律使用 canonical ImageRecognitionResult。
    /// 由 DDM 統一轉成與其他端點一致的 {status, description, data} 格式。
    /// </summary>
    public class GpuRecognizeResponseDto
    {
        public int Status { get; set; }
        public string? Description { get; set; }
        public GpuFoodDataDto? Data { get; set; }
    }

    public class GpuFoodDataDto
    {
        public string? FoodName { get; set; }
        public string? Region { get; set; }
        public decimal? Confidence { get; set; }
        public List<string> Warnings { get; set; } = [];
        public bool NeedsManualReview { get; set; } = true;
        public GpuFoodAnalysisDto? Analysis { get; set; }
        public HSN.FoodSafety.FoodConflict[]? FoodConflicts { get; set; }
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

    /// <summary>
    /// 營養值一律用字串：前端以正規表示式解析，容得下 GPU 可能回的區間值（例如 "250-300"）。
    /// </summary>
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
