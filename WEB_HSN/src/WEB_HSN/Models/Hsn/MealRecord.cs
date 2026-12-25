namespace WEB_HSN.Models.Hsn
{
    public class MealRecord
    {
        public int Id { get; set; }
        public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
        public string Time { get; set; } = DateTime.Now.ToString("HH:mm");
        public string MealType { get; set; } = "午餐";
        public string Name { get; set; } = "";
        public string Image { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Ingredients { get; set; } = "";

        public int Calories { get; set; }
        public int Protein { get; set; }
        public int Carbs { get; set; }
        public int Fat { get; set; }

        public string? Notes { get; set; }
        public double Confidence { get; set; } = 0.92;
    }
}
