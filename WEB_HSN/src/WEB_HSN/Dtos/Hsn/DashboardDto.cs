namespace WEB_HSN.Dtos.Hsn
{
    public class DashboardSummaryDto
    {
        public decimal? TotalCalories { get; set; }
        public int MealCount { get; set; }
        public int CaloriesKnownCount { get; set; }
        public bool CaloriesComplete { get; set; }
        public string? DailyAdvice { get; set; }
        public List<string>? MealNames { get; set; }
    }
}
