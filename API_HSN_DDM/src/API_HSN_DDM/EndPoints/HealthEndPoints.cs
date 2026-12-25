using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;

namespace API_HSN_DDM.EndPoints
{
    public class HealthEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("health").WithTags("健康指標管理 (Health)")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            group.MapPost("/RecordHealthMetric", async (IHsnHttpServices svc, HealthMetricCreateDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId) && dto.UserId <= 0)
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 與 userId 至少需提供一個" }, statusCode: 400);
                if (dto.Weight.HasValue && (dto.Weight < 1 || dto.Weight > 500))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "weight 需在 1-500 kg 之間" }, statusCode: 400);
                return Results.Ok(await svc.RecordHealthMetricAsync(dto));
            });

            group.MapPost("/GetLatestHealthMetric", async (IHsnHttpServices svc, UserIdDto dto) =>
                Results.Ok(await svc.GetLatestHealthMetricAsync(dto.UserId.ToString())));

            group.MapPost("/GetHealthMetricHistory", async (IHsnHttpServices svc, HealthMetricQueryDto dto) =>
                Results.Ok(await svc.GetHealthMetricHistoryAsync(dto)));

            group.MapPost("/GetMyHealthMetricHistory", async (
                IHsnHttpServices svc, CurrentUserAccessor current, HealthMetricRangeDto dto) =>
            {
                if (!current.UserId.HasValue) return Results.Unauthorized();
                return Results.Ok(await svc.GetHealthMetricHistoryAsync(new HealthMetricQueryDto
                {
                    UserId = current.UserId.Value,
                    StartDate = dto.StartDate,
                    EndDate = dto.EndDate
                }));
            });
        }
    }
}
