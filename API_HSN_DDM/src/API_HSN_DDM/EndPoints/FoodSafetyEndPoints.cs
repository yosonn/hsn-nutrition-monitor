using API_HSN_DDM.Interfaces;
using HSN.FoodSafety;

namespace API_HSN_DDM.EndPoints;

public sealed class FoodSafetyEndPoints : IEndPoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/food-safety").RequireAuthorization().WithTags("Food safety");
        group.MapPost("/profile", async (IHsnHttpServices service) =>
            Output(await service.GetFoodSafetyProfileAsync()));
        group.MapPost("/save", async (IHsnHttpServices service, FoodSafetyUpdate update) =>
        {
            var (status, profile) = await service.SaveFoodSafetyProfileAsync(update);
            if (profile is not null) return Results.Ok(profile);
            return Results.StatusCode(status is 400 or 401 or 404 or 409 ? status : 503);
        });
        group.MapPost("/check", async (IHsnHttpServices service, FoodSafetyCheck check) =>
            check.MealName is { Length: > 300 } || check.Ingredients is { Length: > 4000 }
                ? Results.BadRequest() : Output(await service.CheckFoodSafetyAsync(check)));
        group.MapPost("/alerts", async (IHsnHttpServices service, FoodSafetyDay day) =>
            day.Date.Year < 1753 || day.Date == DateOnly.MaxValue || day.LogId is <= 0
                ? Results.BadRequest() : Output(await service.GetFoodConflictsAsync(day)));
    }

    private static IResult Output<T>(T? value) where T : class =>
        value is null ? Results.StatusCode(503) : Results.Ok(value);
}
