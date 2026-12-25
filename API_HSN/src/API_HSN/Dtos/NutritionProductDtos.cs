namespace API_HSN.Dtos;

public sealed class NutritionProductListRequestDto
{
    public bool IncludeInactive { get; set; }
    public bool MineOnly { get; set; } = true;
}

public class NutritionProductValuesDto
{
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string UnitMode { get; set; } = "g";
    public decimal BaseQuantity { get; set; }
    public decimal? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public decimal? Sodium { get; set; }
    public decimal? Fiber { get; set; }
    public string? Notes { get; set; }
}

public class NutritionProductSaveDto : NutritionProductValuesDto
{
    public Guid? ProductId { get; set; }
}

public sealed class NutritionProductDto : NutritionProductSaveDto
{
    public int OwnerUserId { get; set; }
    public bool HasImage { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NutritionProductUseRequestDto
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string UnitMode { get; set; } = "g";
    public string MealType { get; set; } = "點心";
    public DateTime? UsedAt { get; set; }
    public string? Notes { get; set; }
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

public sealed class NutritionProductImageDto
{
    public byte[] Bytes { get; set; } = [];
    public string ContentType { get; set; } = "application/octet-stream";
}

public sealed class NutritionLabelJobResultDto : NutritionProductSaveDto
{
    public Guid JobId { get; set; }
    public string WorkerId { get; set; } = "";
    public int Attempt { get; set; }
    public string? RawUnit { get; set; }
    public string? RawBaseQuantity { get; set; }
    public System.Text.Json.JsonElement RawFields { get; set; }
    public List<string> Warnings { get; set; } = [];
    public List<string> MissingFields { get; set; } = [];
}

public sealed class NutritionLabelDraftConfirmRequestDto : NutritionProductValuesDto
{
    public int Attempt { get; set; }
    public bool ConfirmUnknownUnit { get; set; }
}

public sealed class NutritionLabelDraftDto : NutritionProductValuesDto
{
    public Guid JobId { get; set; }
    public Guid ProductId { get; set; }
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
