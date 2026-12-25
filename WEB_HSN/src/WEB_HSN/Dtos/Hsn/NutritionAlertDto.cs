namespace WEB_HSN.Dtos.Hsn;

public sealed class NutritionTargetDto
{
    public decimal? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public decimal? Sodium { get; set; }
    public decimal? Fiber { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public sealed class NutritionAlertDto
{
    public Guid AlertId { get; set; }
    public DateTime AlertDate { get; set; }
    public string NutrientCode { get; set; } = "";
    public string Direction { get; set; } = "";
    public decimal? TargetValue { get; set; }
    public decimal? ActualValue { get; set; }
    public bool IsActive { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public string ReasonCode { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class HealthRecordDto
{
    public int? MetricId { get; set; }
    public decimal? Height { get; set; }
    public decimal? Weight { get; set; }
    public decimal? BloodGlucose { get; set; }
    public string? BloodPressure { get; set; }
    public decimal? ActivityFactor { get; set; }
    public decimal? StressFactor { get; set; }
    public DateTime? RecordDate { get; set; }
}
