namespace WEB_HSN.Dtos.Hsn;

public class NutritionProductSaveDto
{
    public Guid? ProductId { get; set; }
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string UnitMode { get; set; } = "g";
    public decimal BaseQuantity { get; set; } = 100;
    public decimal? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public decimal? Sodium { get; set; }
    public decimal? Fiber { get; set; }
    public string? Notes { get; set; }
}

public sealed class NutritionProductDto : NutritionProductSaveDto
{
    public bool HasImage { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NutritionProductUseResultDto
{
    public int LogId { get; set; }
    public Guid UseId { get; set; }
    public decimal? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public decimal? Sodium { get; set; }
    public decimal? Fiber { get; set; }
}

public sealed class NutritionLabelDraftDto : NutritionProductSaveDto
{
    public Guid JobId { get; set; }
    public int Attempt { get; set; }
    public string Status { get; set; } = "pending";
    public string? RawUnit { get; set; }
    public string? RawBaseQuantity { get; set; }
    public string RawFieldsJson { get; set; } = "{}";
    public List<string> Warnings { get; set; } = [];
    public List<string> MissingFields { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}

public sealed class NutritionLabelDraftConfirmRequestDto : NutritionProductSaveDto
{
    public Guid JobId { get; set; }
    public int Attempt { get; set; }
    public bool ConfirmUnknownUnit { get; set; }
}
