using API_HSN_DDM.Contracts;
using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Models;
using API_HSN_DDM.Security;
using System.Globalization;
using System.Text.Json;

namespace API_HSN_DDM.Services;

public sealed class NutritionJobContextInvalidException : Exception { }
public sealed class NutritionJobContextUnavailableException : Exception { }

public static class NutritionJobContextBuilder
{
    public static async Task<NutritionWorkflowRequest> BuildAsync(
        IHsnHttpServices service,
        CurrentUserAccessor current,
        AiJobEnqueueRequestDto request,
        bool localMode = false)
    {
        if (string.IsNullOrWhiteSpace(current.Username)) throw new NutritionJobContextInvalidException();
        var dateText = request.JobType == "daily_analysis" ? request.TargetDate : request.RecordDate;
        if (!DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var dateOnly)) throw new NutritionJobContextInvalidException();
        var date = dateOnly.ToDateTime(TimeOnly.MinValue);
        int? logId = null;
        if (request.JobType == "meal_analysis")
        {
            if (!int.TryParse(request.LogId, out var parsedLogId) || parsedLogId <= 0)
                throw new NutritionJobContextInvalidException();
            logId = parsedLogId;
        }
        else if (request.JobType != "daily_analysis") throw new NutritionJobContextInvalidException();

        var profileTask = service.GetUserProfileAsync(current.Username);
        var targetsTask = service.GetNutritionTargetsAsync();
        var diseasesTask = service.GetUserDiseasesAsync(current.Username);
        var restrictionsTask = service.GetUserDietRestrictionsAsync(current.Username);
        var mealsTask = service.GetDietLogsAsync(current.Username, date, logId, includePhotos: false);
        var conflictsTask = service.GetFoodConflictsAsync(new(dateOnly, logId));
        var safetyTask = service.GetFoodSafetyProfileAsync();
        await Task.WhenAll(profileTask, targetsTask, diseasesTask, restrictionsTask, mealsTask, conflictsTask, safetyTask);

        if (profileTask.Result is null || profileTask.Result.Status != ResponseStatus.Success
            || profileTask.Result.Results is null || profileTask.Result.Results.Count == 0
            || diseasesTask.Result is null || diseasesTask.Result.Status != ResponseStatus.Success
            || diseasesTask.Result.Results is null
            || restrictionsTask.Result is null || restrictionsTask.Result.Status != ResponseStatus.Success
            || restrictionsTask.Result.Results is null
            || mealsTask.Result is null || mealsTask.Result.Status != ResponseStatus.Success
            || mealsTask.Result.Results is null || conflictsTask.Result is null || safetyTask.Result is null)
            throw new NutritionJobContextUnavailableException();

        var meals = mealsTask.Result.Results.ToArray();
        if (logId.HasValue && (meals.Length != 1 || meals[0].LogId != logId))
            throw new NutritionJobContextInvalidException();

        try
        {
            var context = NutritionJobContextPolicy.Create(
                request.JobType,
                date,
                profileTask.Result.Results.FirstOrDefault(),
                targetsTask.Result,
                diseasesTask.Result.Results,
                restrictionsTask.Result.Results,
                meals, localMode || meals.Length > NutritionJobContextPolicy.DifyDailyMealLimit, safetyTask.Result.SelectedIngredients());
            context.FoodConflicts = conflictsTask.Result.Take(96).ToArray();
            return context;
        }
        catch (NutritionJobContextValidationException)
        {
            throw new NutritionJobContextInvalidException();
        }
    }

}
