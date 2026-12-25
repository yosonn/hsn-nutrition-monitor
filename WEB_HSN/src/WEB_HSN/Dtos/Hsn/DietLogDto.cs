namespace WEB_HSN.Dtos.Hsn
{
    public class DietLogDetailDto
    {
        public int EstimatedNutrients { get; set; }
        public bool CanEstimateNutrition { get; set; }
        // 必須是 int：LOG_ID 在資料庫與 DDM 都是整數，後端回的 JSON 是數字。
        // 宣告成 string 會讓 System.Text.Json 丟 JsonException（預設不做數字→字串轉換），
        // 整個回應反序列化失敗變成 null，畫面就成了「這一天沒有任何飲食紀錄」。
        public int? LogId { get; set; }
        public string? MealType { get; set; }
        public DateTime? RecordDate { get; set; }
        public string? PhotoBase64 { get; set; }
        public string? MealName { get; set; }
        public decimal? TotalCalories { get; set; }
        public decimal? Protein { get; set; }
        public decimal? Carbs { get; set; }
        public decimal? Fat { get; set; }
        public decimal? Sodium { get; set; }
        public decimal? Fiber { get; set; }
        public decimal? Confidence { get; set; }
        public string? WarningsJson { get; set; }
        public bool? NeedsManualReview { get; set; }
        public string? RecipeContent { get; set; }
        public string? DietaryAdvice { get; set; }

        public string? LeftoverFoodName { get; set; }
        public string? LeftoverPhotoBase64 { get; set; }
        public string? LeftoverBreakdownJson { get; set; }
        public string? LeftoverBreakdownVersion { get; set; }
        public decimal? DeductedCalories { get; set; }
        public decimal? DeductedProtein { get; set; }
        public decimal? DeductedCarbs { get; set; }
        public decimal? DeductedFat { get; set; }
        public decimal? DeductedSodium { get; set; }
        public decimal? DeductedFiber { get; set; }

        public decimal? FoodWeight { get; set; }
        public decimal? LeftoverWeight { get; set; }
        public bool? IsLeftover { get; set; }
        public string? Ingredients { get; set; }
        public string? Portion { get; set; }
        public string? Notes { get; set; }
    }

    public class DietLogHistoryDto
    {
        public string? Date { get; set; }
        public decimal? TotalCalories { get; set; }
        public decimal? TotalProtein { get; set; }
        public decimal? TotalCarbs { get; set; }
        public decimal? TotalFat { get; set; }
        public decimal? TotalSodium { get; set; }
        public decimal? TotalFiber { get; set; }
        public int MealCount { get; set; }
        public int PhotoCount { get; set; }
        public int CaloriesKnownCount { get; set; }
        public int ProteinKnownCount { get; set; }
        public int CarbsKnownCount { get; set; }
        public int FatKnownCount { get; set; }
        public int SodiumKnownCount { get; set; }
        public int FiberKnownCount { get; set; }
        public bool NutritionComplete { get; set; }
        public List<string>? MealTypes { get; set; }
        public string? DailyAdvice { get; set; }
        /// <summary>當日 AI 短建議 JSON（LLM5），供卡片顯示</summary>
        public string? AiShortJson { get; set; }
    }
}
