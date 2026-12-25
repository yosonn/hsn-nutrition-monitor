using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Contracts;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Models;
using API_HSN_DDM.Security;
using API_HSN_DDM.Services;

namespace API_HSN_DDM.EndPoints;

public sealed class AiJobEndPoints : IEndPoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("jobs").WithTags("AI jobs")
            .RequireAuthorization()
            .AddEndpointFilter<CurrentUserEndpointFilter>();

        group.MapPost("/EnqueueJob", async (
            IHsnHttpServices svc, NutritionAnalysisQueue analysis, AiJobEnqueueRequestDto request) =>
        {
            if (request.JobType is "daily_analysis" or "meal_analysis")
            {
                try
                {
                    var queued = await analysis.EnqueueAsync(request);
                    return queued is null ? Results.Conflict() : Results.Ok(AiJobPublicMapper.ToPublic(queued));
                }
                catch (NutritionJobContextInvalidException) { return Results.BadRequest(); }
                catch (NutritionJobContextUnavailableException)
                {
                    return Results.Problem("nutrition context unavailable", statusCode: 503);
                }
            }
            if (request.JobType != "contract_fake") return Results.BadRequest();
            var job = await svc.EnqueueAiJobAsync(request);
            return job is null ? Results.BadRequest() : Results.Ok(AiJobPublicMapper.ToPublic(job));
        });
        group.MapPost("/GetUserJobs", async (IHsnHttpServices svc, AiJobListRequestDto request) =>
        {
            if (request.IncludeHistory && (!request.MineOnly || string.IsNullOrWhiteSpace(request.EntityId)
                || request.JobType is not ("meal_analysis" or "daily_analysis"))) return Results.BadRequest();
            var jobs = await svc.GetAiJobsAsync(request) ?? [];
            if (request.IncludeHistory) return Results.Ok(jobs.Select(AiJobPublicMapper.ToHistory));
            return Results.Ok(jobs.Select(AiJobPublicMapper.ToPublic));
        });
        group.MapPost("/GetJob", async (IHsnHttpServices svc, AiJobIdRequestDto request) =>
        {
            var job = await svc.GetAiJobAsync(request.JobId);
            return job is null ? Results.NotFound() : Results.Ok(AiJobPublicMapper.ToPublic(job));
        });
        group.MapPost("/RetryJob", async (IHsnHttpServices svc, AiJobIdRequestDto request) =>
        {
            var job = await svc.RetryAiJobAsync(request.JobId);
            return job is null ? Results.Conflict() : Results.Ok(AiJobPublicMapper.ToPublic(job));
        });
        group.MapPost("/CancelJob", async (IHsnHttpServices svc, AiJobIdRequestDto request) =>
            await svc.CancelAiJobAsync(request.JobId) ? Results.Ok() : Results.Conflict());
        group.MapPost("/QueueHealthyRecipe", async (
            IHsnHttpServices svc, CurrentUserAccessor current, HealthyRecipeQueueOptionsDto options) =>
        {
            if (string.IsNullOrWhiteSpace(current.Username)) return Results.Unauthorized();
            var version = await svc.GetAiContextVersionAsync();
            if (version is null) return Results.Problem("nutrition context unavailable", statusCode: 503);
            var profileTask = svc.GetUserProfileAsync(current.Username);
            var targetsTask = svc.GetNutritionTargetsAsync();
            var diseasesTask = svc.GetUserDiseasesAsync(current.Username);
            var restrictionsTask = svc.GetUserDietRestrictionsAsync(current.Username);
            var mealsTask = svc.GetDietLogsAsync(current.Username, DateTime.Today, includePhotos: false);
            var safetyTask = svc.GetFoodSafetyProfileAsync();
            await Task.WhenAll(profileTask, targetsTask, diseasesTask, restrictionsTask, mealsTask, safetyTask);
            if (profileTask.Result is null || profileTask.Result.Status != ResponseStatus.Success
                || profileTask.Result.Results is null || profileTask.Result.Results.Count == 0
                || diseasesTask.Result is null || diseasesTask.Result.Status != ResponseStatus.Success
                || diseasesTask.Result.Results is null
                || restrictionsTask.Result is null || restrictionsTask.Result.Status != ResponseStatus.Success
                || restrictionsTask.Result.Results is null
                || mealsTask.Result is null || mealsTask.Result.Status != ResponseStatus.Success
                || mealsTask.Result.Results is null)
                return Results.Problem("nutrition context unavailable", statusCode: 503);
            var context = HealthyRecipeContextPolicy.Build(
                options,
                profileTask.Result.Results.FirstOrDefault(),
                targetsTask.Result,
                diseasesTask.Result.Results,
                restrictionsTask.Result.Results,
                mealsTask.Result.Results,
                DateTime.Today);
            var safety = await safetyTask;
            if (safety is null) return Results.Problem("nutrition context unavailable", statusCode: 503);
            context.Medications = safety.SelectedIngredients();
            context.ExpectedContextVersion = version;
            var job = await svc.EnqueueHealthyRecipeAsync(context);
            return job is null ? Results.Conflict() : Results.Ok(AiJobPublicMapper.ToPublic(job));
        });
    }
}
