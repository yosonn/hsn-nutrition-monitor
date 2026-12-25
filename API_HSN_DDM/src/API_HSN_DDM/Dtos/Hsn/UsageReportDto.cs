namespace API_HSN_DDM.Dtos.Hsn;

public sealed class UsageJobAggregateDto
{
    public string JobType { get; set; } = "";
    public string Status { get; set; } = "";
    public int Count { get; set; }
}

public sealed class UsageReportDto
{
    public int ActiveAccounts { get; set; }
    public int DietLogs { get; set; }
    public int NutritionProducts { get; set; }
    public int ActiveAlerts { get; set; }
    public DateTime? LatestActivityUtc { get; set; }
    public IReadOnlyList<UsageJobAggregateDto> Jobs { get; set; } = [];
}
