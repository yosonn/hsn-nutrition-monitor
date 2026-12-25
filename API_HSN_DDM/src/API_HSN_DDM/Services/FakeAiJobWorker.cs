using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;

namespace API_HSN_DDM.Services;

public sealed class FakeAiJobWorker(IAiJobWorkerClient client, ILogger<FakeAiJobWorker> logger) : BackgroundService
{
    private const string WorkerId = "school-fake-worker";
    private static readonly string[] SupportedJobTypes = ["contract_fake"];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var job = await client.ClaimAsync(WorkerId, SupportedJobTypes, stoppingToken);
            if (job is null)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                continue;
            }

            try
            {
                // Deterministic local result: no model, network or image call.
                var result = "{\"provider\":\"fake\",\"status\":\"succeeded\"}";
                await client.CompleteAsync(job.JobId, WorkerId, job.AttemptCount, result, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Fake AI worker processing failed: {ExceptionType}", ex.GetType().Name);
                await client.FailAsync(job.JobId, WorkerId, job.AttemptCount, true,
                    "fake_worker_error", "fake worker failed", stoppingToken);
            }
        }
    }
}
