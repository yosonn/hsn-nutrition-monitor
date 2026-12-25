using API_HSN.Interfaces;
using API_HSN.Security;
using API_HSN.Services;
using HSN.FoodSafety;

namespace API_HSN.EndPoints;

public sealed class FoodSafetyEndPoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/hsn/food-safety").RequireAuthorization().WithTags("Food safety");
        group.MapPost("/profile", async (FoodSafetyService service, CurrentUserAccessor current, CancellationToken token) =>
            current.UserId is { } user ? Results.Ok(await service.GetProfileAsync(user, token)) : Results.Unauthorized());
        group.MapPost("/save", async (FoodSafetyService service, CurrentUserAccessor current, FoodSafetyUpdate request,
            CancellationToken token) =>
        {
            if (current.UserId is not { } user) return Results.Unauthorized();
            var code = await service.SaveProfileAsync(user, request, token);
            return code == 200 ? Results.Ok(await service.GetProfileAsync(user, token)) : Results.StatusCode(code);
        });
        group.MapPost("/check", async (FoodSafetyService service, CurrentUserAccessor current, FoodSafetyCheck request,
            CancellationToken token) =>
        {
            if (current.UserId is not { } user) return Results.Unauthorized();
            if (request.MealName is { Length: > 300 } || request.Ingredients is { Length: > 4000 }) return Results.BadRequest();
            return Results.Ok(await service.CheckAsync(user, request, token));
        });
        group.MapPost("/alerts", async (FoodSafetyService service, CurrentUserAccessor current, FoodSafetyDay request,
            CancellationToken token) =>
        {
            if (current.UserId is not { } user) return Results.Unauthorized();
            if (request.Date.Year < 1753 || request.Date == DateOnly.MaxValue || request.LogId is <= 0)
                return Results.BadRequest();
            return Results.Ok(await service.GetAlertsAsync(user, request, token));
        });
        group.MapPost("/rules", async (FoodSafetyService service, CurrentUserAccessor current, CancellationToken token) =>
            current.UserId is { } user ? Results.Ok(await service.GetRulesAsync(user, token)) : Results.Unauthorized());
    }
}
