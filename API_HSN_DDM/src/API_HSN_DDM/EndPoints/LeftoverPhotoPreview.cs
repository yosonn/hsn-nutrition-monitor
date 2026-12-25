using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Models;
using API_HSN_DDM.Security;
using API_HSN_DDM.Services;
using HSN.Leftovers;
using Microsoft.AspNetCore.Mvc;

namespace API_HSN_DDM.EndPoints;

internal static class LeftoverPhotoPreview
{
    public static async Task<IResult> HandleAsync(
        [FromServices] CurrentUserAccessor current,
        [FromServices] IHsnHttpServices hsn,
        [FromServices] QwenVlmImageRecognitionProvider vision,
        [FromServices] LeftoverPhotoTicket tickets,
        IFormFile image,
        [FromQuery] int logId,
        [FromQuery] DateOnly recordDate,
        CancellationToken cancellationToken)
    {
        if (current.UserId is not int userId || string.IsNullOrWhiteSpace(current.Username))
            return Results.Unauthorized();
        if (logId <= 0 || image.Length is <= 0 or > ImageInputValidator.MaxImageBytes)
            return Results.BadRequest();

        using var memory = new MemoryStream();
        await image.CopyToAsync(memory, cancellationToken);
        var after = memory.ToArray();
        if (!ImageInputValidator.TryDetectContentType(after, out var afterType))
            return Results.BadRequest();

        var lookup = await hsn.GetDietLogsAsync(current.Username, recordDate.ToDateTime(TimeOnly.MinValue), logId);
        if (lookup?.Status != ResponseStatus.Success) return Results.NotFound();
        var original = lookup.Results?.FirstOrDefault(meal => meal.LogId == logId);
        if (original is null) return Results.NotFound();

        var before = ReadPhoto(original.PhotoBase64);
        if (before is null || !ImageInputValidator.TryDetectContentType(before, out var beforeType))
            return Results.Ok(new LeftoverPreviewDto("missing_before", Ticket: tickets.Issue(userId, logId, after)));

        var plan = LeftoverComposition.Plan(original);
        LeftoverVisionResult result;
        try
        {
            result = await vision.CompareLeftoverAsync(
                new() { Bytes = before, ContentType = beforeType, FileName = "before" },
                new() { Bytes = after, ContentType = afterType, FileName = "after" },
                plan.Select(food => food.Name).ToArray(), cancellationToken);
        }
        catch (ImageRecognitionException error)
        {
            return Results.Ok(new LeftoverPreviewDto(error.Failure == ImageRecognitionFailure.RateLimited
                ? "busy" : "unavailable"));
        }

        if (result.Status == "different") return Results.Ok(new LeftoverPreviewDto("different"));

        var ticket = tickets.Issue(userId, logId, after);
        var percent = result.RemainingPercent;
        var originalAmounts = new LeftoverAmounts(original.FoodWeight is > 0 ? original.FoodWeight : null, original.TotalCalories, original.Protein,
            original.Carbs, original.Fat, original.Sodium, original.Fiber);
        if (plan.Count == 0)
            return Results.Ok(percent is 0 or 100
                ? new LeftoverPreviewDto("estimated", percent, originalAmounts.Scale(percent.Value / 100m), ticket)
                : new LeftoverPreviewDto("uncertain", Ticket: ticket));

        var fractions = result.ComponentPercents;
        if (fractions?.Count != plan.Count)
            fractions = percent is 0 or 100 || plan.Count == 1
                ? plan.Select(_ => (decimal?)percent).ToArray() : null;
        else
            fractions = LeftoverComposition.Reconcile(plan, fractions, result.ObservedComponents, percent);
        var components = LeftoverComposition.Allocate(plan, originalAmounts, fractions);
        var totals = LeftoverAmounts.FromComponents(components).CapAt(originalAmounts);
        if (percent is 0 or 100 && components.All(part => part.RemainingPercent == percent))
            totals = originalAmounts.Scale(percent.Value / 100m);
        var displayedPercent = components.All(x => x.RemainingPercent.HasValue)
            ? (int?)Math.Round(components.Select((part, i) => part.RemainingPercent!.Value * plan[i].Share).Sum(),
                MidpointRounding.AwayFromZero)
            : null;
        var note = plan.Any(x => x.ExcludedFromNutrition) ? MealNutritionEstimator.UnidentifiedPancakeDrinkNote : null;
        return Results.Ok(new LeftoverPreviewDto(displayedPercent.HasValue ? "estimated" : "uncertain", displayedPercent,
            totals, ticket, components, note));
    }

    private static byte[]? ReadPhoto(string? base64)
    {
        const int maxLength = (ImageInputValidator.MaxImageBytes + 2) / 3 * 4;
        if (string.IsNullOrWhiteSpace(base64) || base64.Length > maxLength) return null;
        try
        {
            var bytes = Convert.FromBase64String(base64);
            return bytes.Length <= ImageInputValidator.MaxImageBytes ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
