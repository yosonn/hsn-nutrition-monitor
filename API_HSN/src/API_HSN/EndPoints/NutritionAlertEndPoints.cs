using API_HSN.Dtos;
using API_HSN.Interfaces;

namespace API_HSN.EndPoints;

public sealed class NutritionAlertEndPoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("nutrition-monitoring").RequireAuthorization();
        group.MapPost("/targets/get", async (INutritionAlertService service) =>
        {
            var targets = await service.GetTargetsAsync();
            return targets is null ? Results.Unauthorized() : Results.Ok(targets);
        });
        group.MapPost("/targets/save", async (INutritionAlertService service, NutritionTargetDto request) =>
        {
            var targets = await service.SaveTargetsAsync(request);
            return targets is null ? Results.BadRequest() : Results.Ok(targets);
        });
        group.MapPost("/alerts/refresh", async (INutritionAlertService service, NutritionAlertRefreshDto request) =>
            Results.Ok(await service.RefreshAsync(request)));
        group.MapPost("/alerts/list", async (INutritionAlertService service, NutritionAlertListDto request) =>
            Results.Ok(await service.ListAsync(request)));
        group.MapPost("/alerts/read", async (INutritionAlertService service, NutritionAlertReadDto request) =>
            await service.MarkReadAsync(request.AlertId) ? Results.Ok() : Results.NotFound());
    }
}
