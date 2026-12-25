using API_HSN.Interfaces;

namespace API_HSN.EndPoints;

public sealed class UsageReportEndPoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("usage-report/aggregate", async (IUsageReportService service) =>
        {
            var report = await service.GetAsync();
            return report is null ? Results.Forbid() : Results.Ok(report);
        }).RequireAuthorization("AdminOnly");
    }
}
