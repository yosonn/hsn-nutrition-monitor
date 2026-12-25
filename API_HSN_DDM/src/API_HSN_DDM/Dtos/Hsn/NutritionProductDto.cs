namespace API_HSN_DDM.Dtos.Hsn;

public class NutritionProductSaveDto
{
    public Guid? ProductId { get; set; }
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

public sealed class NutritionLabelDraftRequestDto
{
    public Guid JobId { get; set; }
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
}

public sealed class NutritionLabelDraftConfirmRequestDto : NutritionProductValuesDto
{
    public Guid JobId { get; set; }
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

public sealed class NutritionProductDto : NutritionProductSaveDto
{
    public int OwnerUserId { get; set; }
    public bool HasImage { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NutritionProductPublicDto : NutritionProductSaveDto
{
    public bool HasImage { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NutritionProductListRequestDto
{
    public bool IncludeInactive { get; set; }
    public bool MineOnly { get; set; } = true;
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

public static class NutritionProductPublicMapper
{
    public static NutritionProductPublicDto ToPublic(NutritionProductDto value) => new()
    {
        ProductId = value.ProductId, Name = value.Name, Brand = value.Brand,
        UnitMode = value.UnitMode, BaseQuantity = value.BaseQuantity,
        Calories = value.Calories, Protein = value.Protein, Carbs = value.Carbs,
        Fat = value.Fat, Sodium = value.Sodium, Fiber = value.Fiber, Notes = value.Notes,
        HasImage = value.HasImage, IsActive = value.IsActive,
        CreatedAt = value.CreatedAt, UpdatedAt = value.UpdatedAt
    };
}
