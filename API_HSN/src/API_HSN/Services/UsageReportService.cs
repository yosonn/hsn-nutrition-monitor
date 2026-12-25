using API_HSN.Dtos;
using API_HSN.Interfaces;
using API_HSN.Security;
using Microsoft.Data.SqlClient;

namespace API_HSN.Services;

public sealed class UsageReportService(IConfiguration configuration, CurrentUserAccessor current)
    : IUsageReportService
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
    private readonly CurrentUserAccessor _current = current;

    public async Task<UsageReportDto?> GetAsync()
    {
        if (!_current.IsAdmin) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        var report = new UsageReportDto
        {
            ActiveAccounts = await CountAsync(connection, "SELECT COUNT(1) FROM dbo.USER_ACCOUNTS WHERE IS_ACTIVE=1"),
            DietLogs = await CountAsync(connection, "SELECT COUNT(1) FROM dbo.DIET_LOGS"),
            NutritionProducts = await CountAsync(connection, "SELECT COUNT(1) FROM dbo.NUTRITION_PRODUCTS"),
            ActiveAlerts = await CountAsync(connection, "SELECT COUNT(1) FROM dbo.NUTRITION_ALERTS WHERE IS_ACTIVE=1"),
            LatestActivityUtc = await LatestAsync(connection),
            Jobs = await JobsAsync(connection)
        };
        return report;
    }

    private static async Task<int> CountAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static async Task<DateTime?> LatestAsync(SqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT MAX(ActivityAt) FROM (
 SELECT MAX(UPDATED_AT) ActivityAt FROM dbo.AI_JOBS
 UNION ALL SELECT MAX(UPDATED_AT) FROM dbo.NUTRITION_PRODUCTS
 UNION ALL SELECT MAX(UPDATED_AT) FROM dbo.NUTRITION_ALERTS
) activity";
        var value = await command.ExecuteScalarAsync();
        if (value is null or DBNull) return null;
        return DateTime.SpecifyKind(Convert.ToDateTime(value), DateTimeKind.Utc);
    }

    private static async Task<IReadOnlyList<UsageJobAggregateDto>> JobsAsync(SqlConnection connection)
    {
        var result = new List<UsageJobAggregateDto>();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT JOB_TYPE, STATUS, COUNT(1) FROM dbo.AI_JOBS GROUP BY JOB_TYPE, STATUS";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var type = reader.GetString(0);
            var status = reader.GetString(1);
            if (!UsageReportPolicy.IncludeJobAggregate(type, status)) continue;
            result.Add(new UsageJobAggregateDto { JobType = type, Status = status, Count = reader.GetInt32(2) });
        }
        return result;
    }
}
