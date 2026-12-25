namespace WEB_HSN.Dtos.Hsn
{
    public class UserProfileDto
    {
        public string? Medications { get; set; }
        public string? UserName { get; set; }
        public List<string>? Diseases { get; set; }
        public string? BloodPressure { get; set; }
        public decimal? BloodGlucose { get; set; }
        public decimal? Height { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BMI { get; set; }
        public decimal? ActivityFactor { get; set; }
        public decimal? StressFactor { get; set; }
        public string? Gender { get; set; }
        public DateTime? Birthday { get; set; }
        public int? Age { get; set; }
        public string ExperienceMode { get; set; } = "standard";
    }

    // 欄位名須與後端一致：目前資料庫使用本機整數識別值，
    // 後端早就改回 int 的 CategoryId / UserDiseaseId，導致下拉選單的值一直是 null。
    public class DiseaseCategoryDto
    {
        public int? CategoryId { get; set; }
        public string? CatName { get; set; }
    }

    public class UserDiseaseDto
    {
        public int? UserDiseaseId { get; set; }
        public int? CategoryId { get; set; }
        public string? CatName { get; set; }
    }

    // ===== 飲食禁忌與過敏原 =====

    public class DietRestrictionCategoryDto
    {
        public int? RestrictionId { get; set; }
        public string? RestrictionName { get; set; }
        /// <summary>「過敏原」或「飲食禁忌」</summary>
        public string? RestrictionType { get; set; }
    }

    public class UserDietRestrictionDto
    {
        public int? UserRestrictionId { get; set; }
        public int? RestrictionId { get; set; }
        public string? RestrictionName { get; set; }
        public string? RestrictionType { get; set; }
    }

    public class HealthMetricUpdateDto
    {
        public string? UserId { get; set; }
        public int? UserHeight { get; set; }
        public decimal? UserWeight { get; set; }
    }
}
