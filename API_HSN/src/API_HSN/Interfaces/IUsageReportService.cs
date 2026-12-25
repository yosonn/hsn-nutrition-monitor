using API_HSN.Dtos;

namespace API_HSN.Interfaces;

public interface IUsageReportService
{
    Task<UsageReportDto?> GetAsync();
}
