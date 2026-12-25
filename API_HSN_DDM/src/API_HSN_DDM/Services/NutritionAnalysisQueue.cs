using System.Globalization;
using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;

namespace API_HSN_DDM.Services;

public sealed class NutritionAnalysisQueue(
    IHsnHttpServices service, CurrentUserAccessor current, IConfiguration config, ILogger<NutritionAnalysisQueue> logger)
{
    public async Task<AiJobDto?> EnqueueAsync(AiJobEnqueueRequestDto request, bool reuseCurrent = false)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var version = await service.GetAiContextVersionAsync();
            if (!version.HasValue) throw new NutritionJobContextUnavailableException();
            var context = await NutritionJobContextBuilder.BuildAsync(service, current, request,
                config.GetValue<bool?>("AiJobs:LocalRulesOnly") is true);
            var job = await service.EnqueueAiJobAsync(new()
            {
                JobType = request.JobType,
                EntityId = request.JobType == "daily_analysis" ? request.TargetDate : request.LogId,
                InputJson = LocalNutritionJobPolicy.SerializeForJob(context),
                InputVersion = "2.1",
                ExpectedContextVersion = version,
                ReuseCurrentAnalysis = reuseCurrent,
                MaxAttempts = 3
            });
            if (job is not null) return job;
            // A concurrent profile or meal write can advance the context between read and insert.
            if (await service.GetAiContextVersionAsync() == version) break;
        }
        return null;
    }

    public async Task<bool> QueueSavedMealAsync(int logId, DateTime date, string owner, bool reuseCurrent = false)
    {
        if (!string.Equals(current.Username, owner, StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            var job = await EnqueueAsync(new()
            {
                JobType = "meal_analysis",
                LogId = logId.ToString(CultureInfo.InvariantCulture),
                RecordDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            }, reuseCurrent);
            if (job is not null) return job.Status is "queued" or "running" or "succeeded";
        }
        catch (Exception ex)
        {
            logger.LogWarning("Automatic meal analysis enqueue failed: {Type}", ex.GetType().Name);
            return false;
        }
        logger.LogWarning("Automatic meal analysis enqueue was rejected.");
        return false;
    }
}
