using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;

namespace API_HSN_DDM.EndPoints;

public sealed class NutritionAlertEndPoints : IEndPoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("nutrition-monitoring").RequireAuthorization()
            .AddEndpointFilter<CurrentUserEndpointFilter>();
        group.MapPost("/GetTargets", async (IHsnHttpServices service) =>
            Results.Ok(await service.GetNutritionTargetsAsync()));
        group.MapPost("/SaveTargets", async (IHsnHttpServices service, NutritionTargetDto request) =>
        {
            var result = await service.SaveNutritionTargetsAsync(request);
            return result is null ? Results.BadRequest() : Results.Ok(result);
        });
        group.MapPost("/RefreshAlerts", async (IHsnHttpServices service, NutritionAlertRefreshDto request) =>
            await service.RefreshNutritionAlertsAsync(request) is { } alerts
                ? Results.Ok(alerts) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
        group.MapPost("/ListAlerts", async (IHsnHttpServices service, NutritionAlertListDto request) =>
            await service.ListNutritionAlertsAsync(request) is { } alerts
                ? Results.Ok(alerts) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
        group.MapPost("/ReadAlert", async (IHsnHttpServices service, NutritionAlertReadDto request) =>
            await service.ReadNutritionAlertAsync(request.AlertId) ? Results.Ok() : Results.NotFound());
    }
}
