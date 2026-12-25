using API_HSN_DDM.Contracts;
using API_HSN_DDM.Interfaces;
using System.Text.Json;

namespace API_HSN_DDM.Services;

public sealed class LocalNutritionJobWorker(
    IAiJobWorkerClient jobs,
    INutritionWorkflowClient workflows,
    LocalNutritionLabelReader labels,
    LocalReportRanker ranker,
    IConfiguration configuration,
    ILogger<LocalNutritionJobWorker> logger,
    NutritionJobSignal? signal = null) : BackgroundService
{
    private readonly string _workerId = $"school-local-{Guid.NewGuid():N}"[..25];
    private readonly bool _localRulesOnly = configuration.GetValue<bool?>("AiJobs:LocalRulesOnly") is true;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var job = await jobs.ClaimAsync(
                _workerId,
                LocalNutritionJobPolicy.SupportedJobTypes,
                stoppingToken);
            if (job is null)
            {
                try
                {
                    var maxIdle = TimeSpan.FromSeconds(3);
                    if (signal is null) await Task.Delay(maxIdle, stoppingToken);
                    else await signal.WaitAsync(maxIdle, stoppingToken);
                }
                catch (OperationCanceledException) { break; }
                continue;
            }

            using var processingCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var leaseLost = false;
            var renewal = LocalNutritionJobPolicy.MonitorLeaseAsync(
                token => jobs.RenewAsync(job.JobId, _workerId, job.AttemptCount, token),
                TimeSpan.FromSeconds(40), processingCancellation, () => leaseLost = true);
            try
            {
                if (job.JobType == "nutrition_label_recognition")
                {
                    var token = processingCancellation.Token;
                    var image = await jobs.GetLabelImageAsync(job.JobId, _workerId, job.AttemptCount, token);
                    if (image is null || !Guid.TryParse(job.EntityId, out var productId))
                        throw new LocalNutritionJobInputException();
                    var raw = await labels.ReadAsync(image.Bytes, token);
                    var draft = LocalNutritionLabelReader.ToDraft(job.JobId, productId, _workerId, job.AttemptCount, raw);
                    if (leaseLost || token.IsCancellationRequested) continue;
                    if (draft is null)
                        await FailAsync(job.JobId, job.AttemptCount, new(false, "label_unreadable", "label unreadable"), stoppingToken);
                    else if (!await jobs.SaveLabelDraftAsync(draft, token))
                        logger.LogWarning("Nutrition label draft write rejected");
                    continue;
                }
                var request = LocalNutritionJobPolicy.MapJob(job.JobType, job.InputJson, localMode: true);
                var result = await AnalyzeAsync(request, processingCancellation.Token);
                if (leaseLost || processingCancellation.IsCancellationRequested) continue;
                var invalid = LocalNutritionJobPolicy.ValidateResult(result);
                if (invalid is not null)
                {
                    await FailAsync(job.JobId, job.AttemptCount, invalid, stoppingToken);
                    continue;
                }
                result = FoodSafetyWorkflow.Apply(request, result);
                var resultJson = JsonSerializer.Serialize(result);
                if (!await jobs.CompleteAsync(
                        job.JobId, _workerId, job.AttemptCount, resultJson, stoppingToken))
                    logger.LogWarning("Local nutrition worker complete rejected");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException) when (leaseLost)
            {
                logger.LogWarning("Local nutrition worker stopped after lease loss");
            }
            catch (LocalNutritionJobInputException)
            {
                if (leaseLost || processingCancellation.IsCancellationRequested) continue;
                await FailAsync(job.JobId, job.AttemptCount,
                    new(false, "invalid_job_input", "job input invalid"), stoppingToken);
            }
            catch (DifyWorkflowException exception)
            {
                if (leaseLost || processingCancellation.IsCancellationRequested) continue;
                await FailAsync(job.JobId, job.AttemptCount,
                    LocalNutritionJobPolicy.Classify(exception.Failure), stoppingToken);
            }
            catch (Exception)
            {
                if (leaseLost || processingCancellation.IsCancellationRequested) continue;
                await FailAsync(job.JobId, job.AttemptCount,
                    new(true, "worker_processing_error", "worker processing failed"), stoppingToken);
            }
            finally
            {
                processingCancellation.Cancel();
                try { await renewal; }
                catch (OperationCanceledException) when (processingCancellation.IsCancellationRequested) { }
            }
        }
    }

    private async Task<NutritionWorkflowResult> AnalyzeAsync(NutritionWorkflowRequest request, CancellationToken token)
    {
        var recipe = request.AnalysisScope == "recipe";
        var local = recipe ? LocalHealthyRecipes.Build(request) : await LocalMealReport.BuildAsync(request, ranker, token);
        if (_localRulesOnly) return local with { AnalysisMode = "local" };
        if (recipe)
        {
            if (local.RecipeCards.Count < 2 || local.RecipeCards.Any(c => c.Ingredients.Count == 0))
                return local with { AnalysisMode = "local" };
            request.EligibleRecipes = local.RecipeCards;
        }
        if (request.MealCount > NutritionJobContextPolicy.DifyDailyMealLimit)
            return local with { AnalysisMode = "local_fallback" };
        // The local report is already usable. Bound optional enrichment independently
        // of the longer direct-workflow timeout and the two-minute browser poll.
        using var enrichment = CancellationTokenSource.CreateLinkedTokenSource(token);
        enrichment.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            var candidate = await workflows.RunAsync(request, enrichment.Token);
            enrichment.Token.ThrowIfCancellationRequested();
            if (LocalNutritionJobPolicy.ValidateResult(candidate) is null)
            {
                if (recipe && LocalHealthyRecipes.WithOrder(local, candidate.RecipeOrder) is { } ordered)
                    return ordered with { AnalysisMode = "dify", RunId = candidate.RunId };
                if (!recipe && LocalNutritionJobPolicy.MatchesNetIntake(request.MealRecords, candidate.NutritionTotal))
                    return DifyReportEvidence.Attach(request, local, candidate);
            }
            logger.LogWarning("Dify report rejected by nutrition contract");
        }
        catch (OperationCanceledException) when (enrichment.IsCancellationRequested && !token.IsCancellationRequested)
        {
            logger.LogWarning("Dify enrichment exceeded time budget");
        }
        catch (DifyWorkflowException ex) when (!token.IsCancellationRequested)
        {
            logger.LogWarning("Dify report unavailable: {Failure}", ex.Failure);
        }
        token.ThrowIfCancellationRequested();
        return local with { AnalysisMode = "local_fallback" };
    }

    private async Task FailAsync(
        Guid jobId,
        int attempt,
        LocalJobFailure failure,
        CancellationToken cancellationToken)
    {
        if (!await jobs.FailAsync(jobId, _workerId, attempt, failure.Retryable,
                failure.Code, failure.Message, cancellationToken))
            logger.LogWarning("Local nutrition worker failure update rejected: {ErrorCode}", failure.Code);
    }
}
