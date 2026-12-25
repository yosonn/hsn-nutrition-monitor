using API_HSN_DDM.Interfaces;

namespace API_HSN_DDM.EndPoints;

public sealed class UsageReportEndPoints : IEndPoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("usage-report/GetAggregate", async (IHsnHttpServices service) =>
        {
            var report = await service.GetUsageReportAsync();
            return report is null ? Results.Problem("usage report 暫時無法讀取", statusCode: 503) : Results.Ok(report);
        }).RequireAuthorization("AdminOnly");
    }
}
